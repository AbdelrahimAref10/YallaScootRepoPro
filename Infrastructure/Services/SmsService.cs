using Domain.Common;
using Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Infrastructure.Services
{
    /// <summary>SMS settings saved from the admin SMS page (VO_AppSetting, keys Sms.*).</summary>
    public sealed class SmsSettings
    {
        public const string LiveBaseUrl = "https://api.smsmisr.com/api/v2";
        public const string SandboxBaseUrl = "https://api.smsmisr.com/sandbox/api/v2";
        public const string DefaultOtpTemplate = "sys-ar";

        public bool Enabled { get; init; }
        public string ClientId { get; init; } = string.Empty;
        public string ApiKey { get; init; } = string.Empty;
        public string Sender { get; init; } = string.Empty;
        public bool UseSandbox { get; init; }
        public string OtpTemplate { get; init; } = DefaultOtpTemplate;

        public bool IsConfigured =>
            ClientId.Length > 0 && ApiKey.Length > 0 && Sender.Length > 0;

        public string BaseUrl => UseSandbox ? SandboxBaseUrl : LiveBaseUrl;

        public static async Task<SmsSettings> LoadAsync(DatabaseContext context, CancellationToken cancellationToken)
        {
            var values = await context.AppSettings
                .AsNoTracking()
                .Where(s => s.Key.StartsWith("Sms."))
                .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

            string Get(string key) => values.TryGetValue(key, out var v) ? v.Trim() : string.Empty;
            var template = Get(AppSettingKeys.SmsOtpTemplate);

            return new SmsSettings
            {
                Enabled = Get(AppSettingKeys.SmsEnabled) == "true",
                ClientId = Get(AppSettingKeys.SmsClientId),
                ApiKey = Get(AppSettingKeys.SmsApiKey),
                Sender = Get(AppSettingKeys.SmsSender),
                UseSandbox = Get(AppSettingKeys.SmsUseSandbox) == "true",
                OtpTemplate = template.Length > 0 ? template : DefaultOtpTemplate
            };
        }
    }

    /// <summary>
    /// Sends SMS through SMS Misr (https://api.smsmisr.com/api/v2): POST /messages for text, POST /otp for codes.
    /// Both answer 202 when the message is accepted. Off or not configured: nothing is sent and the result says so.
    /// </summary>
    public class SmsService : ISmsService
    {
        private const int MaxStoredResponse = 600;

        private readonly DatabaseContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly ILogger<SmsService> _logger;

        public SmsService(DatabaseContext context, IHttpClientFactory httpClientFactory, IDateTimeProvider dateTimeProvider, ILogger<SmsService> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _dateTimeProvider = dateTimeProvider;
            _logger = logger;
        }

        public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        {
            var settings = await SmsSettings.LoadAsync(_context, cancellationToken);
            return settings.Enabled && settings.IsConfigured;
        }

        public Task<SmsSendResult> SendSmsAsync(string mobileNumber, string message, CancellationToken cancellationToken = default)
            => SendAsync(mobileNumber, cancellationToken, (settings, to) => ("messages", new
            {
                sender = settings.Sender,
                destination = to,
                body = message
            }));

        public Task<SmsSendResult> SendActivationCodeAsync(string mobileNumber, string activationCode, CancellationToken cancellationToken = default)
            => SendAsync(mobileNumber, cancellationToken, (settings, to) => ("otp", new
            {
                sender = settings.Sender,
                to,
                templateCode = settings.OtpTemplate,
                code = activationCode
            }));

        private async Task<SmsSendResult> SendAsync(
            string mobileNumber,
            CancellationToken cancellationToken,
            Func<SmsSettings, string, (string Path, object Body)> build)
        {
            SmsSettings settings;
            try
            {
                settings = await SmsSettings.LoadAsync(_context, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMS settings could not be read");
                return SmsSendResult.Fail("SMS settings could not be read");
            }

            if (!settings.Enabled)
                return SmsSendResult.Fail("SMS is switched off");
            if (!settings.IsConfigured)
                return SmsSendResult.Fail("SMS account id, API key or sender is missing");

            var to = SmsPhoneNumber.ToInternational(mobileNumber);
            if (to == null)
            {
                await RecordAsync(mobileNumber, "invalid number", cancellationToken);
                return SmsSendResult.Fail("Invalid mobile number");
            }

            var (path, body) = build(settings, to);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, $"{settings.BaseUrl}/{path}")
                {
                    Content = JsonContent.Create(body)
                };
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
                request.Headers.Add("X-Client-Id", settings.ClientId);
                request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));

                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(20);
                using var response = await client.SendAsync(request, cancellationToken);
                var text = await response.Content.ReadAsStringAsync(cancellationToken);
                var status = (int)response.StatusCode;
                var mode = settings.UseSandbox ? "sandbox " : string.Empty;

                await RecordAsync(to, $"{mode}{path} HTTP {status} {Cut(text)}", cancellationToken);

                if (response.IsSuccessStatusCode)
                    return SmsSendResult.Ok();

                _logger.LogWarning("SMS Misr {Path} returned {Status}: {Body}", path, status, Cut(text));
                return SmsSendResult.Fail($"SMS provider returned HTTP {status}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMS to {Mobile} failed", Mask(to));
                await RecordAsync(to, $"{path} error: {ex.Message}", cancellationToken);
                return SmsSendResult.Fail("SMS provider could not be reached");
            }
        }

        /// <summary>Keeps the last attempt for the admin page. A failure to write it never breaks sending.</summary>
        private async Task RecordAsync(string mobile, string outcome, CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTimeProvider.Now;
                var value = $"{now:yyyy-MM-dd HH:mm:ss} | {Mask(mobile)} | {outcome}";
                if (value.Length > 1900)
                    value = value[..1900];

                var row = await _context.AppSettings.AsTracking()
                    .FirstOrDefaultAsync(s => s.Key == AppSettingKeys.SmsLastResult, cancellationToken);
                if (row == null)
                    _context.AppSettings.Add(AppSetting.Create(AppSettingKeys.SmsLastResult, value, now, "System"));
                else
                    row.SetValue(value, now, "System");
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save the last SMS result");
            }
        }

        private static string Cut(string text) =>
            text.Length <= MaxStoredResponse ? text : text[..MaxStoredResponse];

        /// <summary>+201012345678 → +2010*****678.</summary>
        private static string Mask(string mobile) =>
            mobile.Length <= 7 ? mobile : mobile[..5] + new string('*', mobile.Length - 8) + mobile[^3..];
    }

    /// <summary>
    /// Turns a stored mobile number into the international form SMS Misr wants (+201012345678).
    /// Customers are stored as country code + the local number as typed, leading 0 included (Egypt: 2001012345678),
    /// so the trunk 0 right after the country code is dropped.
    /// </summary>
    public static class SmsPhoneNumber
    {
        // Two-digit country calling codes; codes starting with 1 or 7 are one digit, every other code is three digits.
        private static readonly HashSet<string> TwoDigitCodes = new()
        {
            "20", "27", "30", "31", "32", "33", "34", "36", "39", "40", "41", "43", "44", "45", "46", "47", "48", "49",
            "51", "52", "53", "54", "55", "56", "57", "58", "60", "61", "62", "63", "64", "65", "66",
            "81", "82", "84", "86", "90", "91", "92", "93", "94", "95", "98"
        };

        public static string? ToInternational(string? mobile)
        {
            var digits = new string((mobile ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.StartsWith("00"))
                digits = digits[2..];

            // A bare Egyptian number: 01012345678.
            if (digits.Length == 11 && digits.StartsWith("01"))
                return "+20" + digits[1..];

            if (digits.Length < 8 || digits.Length > 16)
                return null;

            var codeLength = digits[0] is '1' or '7' ? 1 : TwoDigitCodes.Contains(digits[..2]) ? 2 : 3;
            var code = digits[..codeLength];
            var national = digits[codeLength..];
            if (national.StartsWith('0'))
                national = national[1..];

            return national.Length >= 6 ? $"+{code}{national}" : null;
        }
    }
}
