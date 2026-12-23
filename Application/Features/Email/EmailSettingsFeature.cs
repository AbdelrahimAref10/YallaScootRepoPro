using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Net.Mail;

namespace Application.Features.Email
{
    /// <summary>Admin: the email provider (Brevo) settings. The API key is never sent back, only whether it is set.</summary>
    public class AdminEmailSettingsDto
    {
        public bool Enabled { get; set; }
        public bool HasApiKey { get; set; }
        /// <summary>Last 4 characters of the API key, to tell which key is saved.</summary>
        public string? ApiKeyHint { get; set; }
        public string Sender { get; set; } = string.Empty;
        public string SenderName { get; set; } = EmailSettings.DefaultSenderName;
        /// <summary>API key and sender address are both set.</summary>
        public bool IsConfigured { get; set; }
        /// <summary>Last send attempt: time | address | result. Null before the first one.</summary>
        public string? LastResult { get; set; }
    }

    public record GetEmailSettingsQuery : IRequest<Result<AdminEmailSettingsDto>>;

    /// <summary>Admin: saves the email settings. An empty ApiKey keeps the saved one; ClearApiKey wipes it.</summary>
    public record UpdateEmailSettingsCommand : IRequest<Result<AdminEmailSettingsDto>>
    {
        public bool Enabled { get; set; }
        public string? ApiKey { get; set; }
        public string Sender { get; set; } = string.Empty;
        public string? SenderName { get; set; }
        public bool ClearApiKey { get; set; }
    }

    /// <summary>Admin: sends one test code to an address with the saved settings.</summary>
    public record SendTestEmailCommand : IRequest<Result<AdminEmailSettingsDto>>
    {
        public string Email { get; set; } = string.Empty;
    }

    public class EmailSettingsHandler :
        IRequestHandler<GetEmailSettingsQuery, Result<AdminEmailSettingsDto>>,
        IRequestHandler<UpdateEmailSettingsCommand, Result<AdminEmailSettingsDto>>,
        IRequestHandler<SendTestEmailCommand, Result<AdminEmailSettingsDto>>
    {
        private const int MaxLength = 500;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly IEmailService _emailService;

        public EmailSettingsHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider, IEmailService emailService)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
            _emailService = emailService;
        }

        public async Task<Result<AdminEmailSettingsDto>> Handle(GetEmailSettingsQuery request, CancellationToken cancellationToken)
            => Result.Success(await BuildDtoAsync(cancellationToken));

        public async Task<Result<AdminEmailSettingsDto>> Handle(UpdateEmailSettingsCommand request, CancellationToken cancellationToken)
        {
            var apiKey = request.ApiKey?.Trim() ?? string.Empty;
            var sender = request.Sender?.Trim() ?? string.Empty;
            var senderName = string.IsNullOrWhiteSpace(request.SenderName) ? EmailSettings.DefaultSenderName : request.SenderName.Trim();

            if (new[] { apiKey, sender, senderName }.Any(v => v.Length > MaxLength))
                return Result.Failure<AdminEmailSettingsDto>($"Each value must not exceed {MaxLength} characters");
            if (sender.Length > 0 && !IsEmail(sender))
                return Result.Failure<AdminEmailSettingsDto>("Enter a valid sender email address");

            var existing = await _context.AppSettings
                .AsTracking()
                .Where(s => s.Key.StartsWith("Email.") && s.Key != AppSettingKeys.EmailLastResult)
                .ToListAsync(cancellationToken);

            var savedKey = existing.FirstOrDefault(s => s.Key == AppSettingKeys.EmailApiKey)?.Value ?? string.Empty;
            var keyAfterSave = request.ClearApiKey ? string.Empty : apiKey.Length > 0 ? apiKey : savedKey;
            if (request.Enabled && (sender.Length == 0 || keyAfterSave.Length == 0))
                return Result.Failure<AdminEmailSettingsDto>("Fill in the API key and sender email before switching email on");

            var now = _dateTimeProvider.Now;
            var actor = _userSession.UserName ?? "System";

            void Set(string key, string value)
            {
                var row = existing.FirstOrDefault(s => s.Key == key);
                if (row == null)
                    _context.AppSettings.Add(AppSetting.Create(key, value, now, actor));
                else if (row.Value != value)
                    row.SetValue(value, now, actor);
            }

            Set(AppSettingKeys.EmailEnabled, request.Enabled ? "true" : "false");
            Set(AppSettingKeys.EmailSender, sender);
            Set(AppSettingKeys.EmailSenderName, senderName);
            if (keyAfterSave != savedKey)
                Set(AppSettingKeys.EmailApiKey, keyAfterSave);

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<AdminEmailSettingsDto>($"Failed to save email settings: {saveResult.ErrorMessage}");

            return Result.Success(await BuildDtoAsync(cancellationToken));
        }

        public async Task<Result<AdminEmailSettingsDto>> Handle(SendTestEmailCommand request, CancellationToken cancellationToken)
        {
            var email = request.Email?.Trim() ?? string.Empty;
            if (!IsEmail(email))
                return Result.Failure<AdminEmailSettingsDto>("Enter a valid email address");
            if (!await _emailService.IsAvailableAsync(cancellationToken))
                return Result.Failure<AdminEmailSettingsDto>("Switch email on and save before sending a test");

            var sent = await _emailService.SendActivationCodeAsync(email, Random.Shared.Next(100000, 999999).ToString(), cancellationToken);
            if (!sent.Sent)
                return Result.Failure<AdminEmailSettingsDto>($"Test email was not sent: {sent.Error}");

            return Result.Success(await BuildDtoAsync(cancellationToken));
        }

        private static bool IsEmail(string value) =>
            MailAddress.TryCreate(value, out var address) && address.Address == value;

        private async Task<AdminEmailSettingsDto> BuildDtoAsync(CancellationToken cancellationToken)
        {
            var settings = await EmailSettings.LoadAsync(_context, cancellationToken);
            var lastResult = await _context.AppSettings
                .AsNoTracking()
                .Where(s => s.Key == AppSettingKeys.EmailLastResult)
                .Select(s => s.Value)
                .FirstOrDefaultAsync(cancellationToken);

            return new AdminEmailSettingsDto
            {
                Enabled = settings.Enabled,
                HasApiKey = settings.ApiKey.Length > 0,
                ApiKeyHint = settings.ApiKey.Length >= 4 ? settings.ApiKey[^4..] : null,
                Sender = settings.Sender,
                SenderName = settings.SenderName,
                IsConfigured = settings.IsConfigured,
                LastResult = string.IsNullOrWhiteSpace(lastResult) ? null : lastResult
            };
        }
    }
}
