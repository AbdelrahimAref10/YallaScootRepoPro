using Domain.Common;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;

namespace Infrastructure.Services
{
    /// <summary>Email settings saved from the admin SMS page (VO_AppSetting, keys Email.*).</summary>
    public sealed class EmailSettings
    {
        public const string DefaultSenderName = "YallaScoot";

        public bool Enabled { get; init; }
        public string ApiKey { get; init; } = string.Empty;
        public string Sender { get; init; } = string.Empty;
        public string SenderName { get; init; } = DefaultSenderName;

        public bool IsConfigured => ApiKey.Length > 0 && Sender.Length > 0;

        public static async Task<EmailSettings> LoadAsync(DatabaseContext context, CancellationToken cancellationToken)
        {
            var values = await context.AppSettings
                .AsNoTracking()
                .Where(s => s.Key.StartsWith("Email."))
                .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

            string Get(string key) => values.TryGetValue(key, out var v) ? v.Trim() : string.Empty;
            var name = Get(AppSettingKeys.EmailSenderName);

            return new EmailSettings
            {
                Enabled = Get(AppSettingKeys.EmailEnabled) == "true",
                ApiKey = Get(AppSettingKeys.EmailApiKey),
                Sender = Get(AppSettingKeys.EmailSender),
                SenderName = name.Length > 0 ? name : DefaultSenderName
            };
        }
    }

    /// <summary>
    /// Sends email through Brevo (POST https://api.brevo.com/v3/smtp/email, 201 when accepted). While Brevo is
    /// off, merchant and rider activation emails still go through the SMTP account in appsettings (EmailSettings).
    /// </summary>
    public class EmailService : IEmailService
    {
        private const string BrevoUrl = "https://api.brevo.com/v3/smtp/email";
        private const int MaxStoredResponse = 600;

        private readonly DatabaseContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            DatabaseContext context,
            IHttpClientFactory httpClientFactory,
            IDateTimeProvider dateTimeProvider,
            IConfiguration configuration,
            ILogger<EmailService> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _dateTimeProvider = dateTimeProvider;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        {
            var settings = await EmailSettings.LoadAsync(_context, cancellationToken);
            return settings.Enabled && settings.IsConfigured;
        }

        public Task<EmailSendResult> SendActivationCodeAsync(string toEmail, string activationCode, CancellationToken cancellationToken = default)
            => SendEmailAsync(
                toEmail,
                $"{activationCode} كود تأكيد حسابك في YallaScoot",
                CodeBody(
                    "تأكيد الحساب", "اكتب هذا الكود في التطبيق لتأكيد حسابك. الكود صالح لمدة 24 ساعة.",
                    "Confirm your account", "Enter this code in the app to confirm your account. It is valid for 24 hours.",
                    activationCode),
                cancellationToken);

        public Task<EmailSendResult> SendPasswordResetCodeAsync(string toEmail, string resetCode, CancellationToken cancellationToken = default)
            => SendEmailAsync(
                toEmail,
                $"{resetCode} كود تغيير كلمة المرور في YallaScoot",
                CodeBody(
                    "تغيير كلمة المرور", "اكتب هذا الكود في التطبيق لاختيار كلمة مرور جديدة. الكود صالح لمدة 15 دقيقة.",
                    "Reset your password", "Enter this code in the app to choose a new password. It is valid for 15 minutes.",
                    resetCode),
                cancellationToken);

        public async Task<EmailSendResult> SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(toEmail))
                return EmailSendResult.Fail("Email address is empty");

            EmailSettings settings;
            try
            {
                settings = await EmailSettings.LoadAsync(_context, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email settings could not be read");
                return EmailSendResult.Fail("Email settings could not be read");
            }

            return settings.Enabled && settings.IsConfigured
                ? await SendByBrevoAsync(settings, toEmail.Trim(), subject, htmlBody, cancellationToken)
                : await SendBySmtpAsync(toEmail.Trim(), subject, htmlBody, cancellationToken);
        }

        private async Task<EmailSendResult> SendByBrevoAsync(
            EmailSettings settings, string toEmail, string subject, string htmlBody, CancellationToken cancellationToken)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, BrevoUrl)
                {
                    Content = JsonContent.Create(new
                    {
                        sender = new { name = settings.SenderName, email = settings.Sender },
                        to = new[] { new { email = toEmail } },
                        subject,
                        htmlContent = htmlBody
                    })
                };
                request.Headers.Add("api-key", settings.ApiKey);
                request.Headers.Add("accept", "application/json");

                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(20);
                using var response = await client.SendAsync(request, cancellationToken);
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var status = (int)response.StatusCode;
                if (text.Length > MaxStoredResponse)
                    text = text[..MaxStoredResponse];

                await RecordAsync(toEmail, $"HTTP {status} {text}", cancellationToken);
                if (response.IsSuccessStatusCode)
                    return EmailSendResult.Ok();

                _logger.LogWarning("Brevo returned {Status}: {Body}", status, text);
                return EmailSendResult.Fail($"Email provider returned HTTP {status}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Email to {Email} failed", Mask(toEmail));
                await RecordAsync(toEmail, $"error: {ex.Message}", cancellationToken);
                return EmailSendResult.Fail("Email provider could not be reached");
            }
        }

        private async Task<EmailSendResult> SendBySmtpAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken)
        {
            var section = _configuration.GetSection("EmailSettings");
            var username = (section["Username"] ?? string.Empty).Trim();
            // Gmail app passwords are often copied with spaces.
            var password = (section["Password"] ?? string.Empty).Replace(" ", string.Empty);
            if (username.Length == 0 || password.Length == 0)
                return EmailSendResult.Fail("Email is switched off");

            var from = (section["FromEmail"] ?? string.Empty).Trim();
            try
            {
                using var client = new SmtpClient(
                    section["SmtpServer"] ?? "smtp.gmail.com",
                    int.TryParse(section["SmtpPort"], out var port) ? port : 587)
                {
                    EnableSsl = true,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    UseDefaultCredentials = false,
                    Credentials = new NetworkCredential(username, password),
                    Timeout = 30000
                };
                using var message = new MailMessage
                {
                    From = new MailAddress(from.Length > 0 ? from : username, section["FromName"] ?? EmailSettings.DefaultSenderName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                message.To.Add(new MailAddress(toEmail));
                await client.SendMailAsync(message, cancellationToken);
                return EmailSendResult.Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMTP email to {Email} failed. Check EmailSettings.", Mask(toEmail));
                return EmailSendResult.Fail("Email could not be sent");
            }
        }

        /// <summary>Keeps the last attempt for the admin page. A failure to write it never breaks sending.</summary>
        private async Task RecordAsync(string email, string outcome, CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTimeProvider.Now;
                var value = $"{now:yyyy-MM-dd HH:mm:ss} | {Mask(email)} | {outcome}";
                if (value.Length > 1900)
                    value = value[..1900];

                var row = await _context.AppSettings.AsTracking()
                    .FirstOrDefaultAsync(s => s.Key == AppSettingKeys.EmailLastResult, cancellationToken);
                if (row == null)
                    _context.AppSettings.Add(AppSetting.Create(AppSettingKeys.EmailLastResult, value, now, "System"));
                else
                    row.SetValue(value, now, "System");
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save the last email result");
            }
        }

        private static string Mask(string email)
        {
            var at = email.IndexOf('@');
            return at <= 0 ? "***" : email[..Math.Min(2, at)] + "***" + email[at..];
        }

        private static string CodeBody(string titleAr, string textAr, string titleEn, string textEn, string code) => $@"
<html>
<body style='font-family: Arial, sans-serif; background: #F5F6F8; margin: 0; padding: 24px;'>
  <div style='max-width: 460px; margin: 0 auto; background: #FFFFFF; border-radius: 12px; padding: 28px; text-align: center;'>
    <div style='font-size: 22px; font-weight: bold; color: #E10600; margin-bottom: 20px;'>YallaScoot</div>
    <div dir='rtl'>
      <div style='font-size: 18px; font-weight: bold; color: #1E293B;'>{titleAr}</div>
      <p style='font-size: 14px; color: #475569;'>{textAr}</p>
    </div>
    <div dir='ltr' style='font-size: 32px; font-weight: bold; letter-spacing: 8px; color: #1E293B; background: #F5F6F8; border-radius: 8px; padding: 16px; margin: 16px 0;'>{code}</div>
    <div dir='ltr'>
      <div style='font-size: 16px; font-weight: bold; color: #1E293B;'>{titleEn}</div>
      <p style='font-size: 14px; color: #475569;'>{textEn}</p>
    </div>
    <p style='font-size: 12px; color: #94A3B8;'>إذا لم تطلب هذا الكود فتجاهل الرسالة.<br/>If you did not ask for this code, ignore this email.</p>
  </div>
</body>
</html>";
    }
}
