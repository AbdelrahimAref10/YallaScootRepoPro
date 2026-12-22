using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Sms
{
    /// <summary>Admin: the SMS provider (SMS Misr) settings. The API key is never sent back, only whether it is set.</summary>
    public class AdminSmsSettingsDto
    {
        public bool Enabled { get; set; }
        public string ClientId { get; set; } = string.Empty;
        public bool HasApiKey { get; set; }
        /// <summary>Last 4 characters of the API key, to tell which key is saved.</summary>
        public string? ApiKeyHint { get; set; }
        public string Sender { get; set; } = string.Empty;
        public bool UseSandbox { get; set; }
        public string OtpTemplate { get; set; } = SmsSettings.DefaultOtpTemplate;
        /// <summary>Account id, API key and sender are all set.</summary>
        public bool IsConfigured { get; set; }
        /// <summary>Last send attempt: time | number | result. Null before the first one.</summary>
        public string? LastResult { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }

    public record GetSmsSettingsQuery : IRequest<Result<AdminSmsSettingsDto>>;

    /// <summary>Admin: saves the SMS settings. An empty ApiKey keeps the saved one; ClearApiKey wipes it.</summary>
    public record UpdateSmsSettingsCommand : IRequest<Result<AdminSmsSettingsDto>>
    {
        public bool Enabled { get; set; }
        public string ClientId { get; set; } = string.Empty;
        public string? ApiKey { get; set; }
        public string Sender { get; set; } = string.Empty;
        public bool UseSandbox { get; set; }
        public string? OtpTemplate { get; set; }
        public bool ClearApiKey { get; set; }
    }

    /// <summary>Admin: sends one test code to a number with the saved settings, to check the keys and sender.</summary>
    public record SendTestSmsCommand : IRequest<Result<AdminSmsSettingsDto>>
    {
        public string MobileNumber { get; set; } = string.Empty;
    }

    public class SmsSettingsHandler :
        IRequestHandler<GetSmsSettingsQuery, Result<AdminSmsSettingsDto>>,
        IRequestHandler<UpdateSmsSettingsCommand, Result<AdminSmsSettingsDto>>,
        IRequestHandler<SendTestSmsCommand, Result<AdminSmsSettingsDto>>
    {
        private const int MaxLength = 500;
        private const int MaxSenderLength = 11;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly ISmsService _smsService;

        public SmsSettingsHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider, ISmsService smsService)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
            _smsService = smsService;
        }

        public async Task<Result<AdminSmsSettingsDto>> Handle(GetSmsSettingsQuery request, CancellationToken cancellationToken)
            => Result.Success(await BuildDtoAsync(cancellationToken));

        public async Task<Result<AdminSmsSettingsDto>> Handle(UpdateSmsSettingsCommand request, CancellationToken cancellationToken)
        {
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var apiKey = request.ApiKey?.Trim() ?? string.Empty;
            var sender = request.Sender?.Trim() ?? string.Empty;
            var template = string.IsNullOrWhiteSpace(request.OtpTemplate) ? SmsSettings.DefaultOtpTemplate : request.OtpTemplate.Trim();

            if (new[] { clientId, apiKey, template }.Any(v => v.Length > MaxLength))
                return Result.Failure<AdminSmsSettingsDto>($"Each value must not exceed {MaxLength} characters");
            if (sender.Length > MaxSenderLength)
                return Result.Failure<AdminSmsSettingsDto>($"Sender name must not exceed {MaxSenderLength} characters");

            var existing = await _context.AppSettings
                .AsTracking()
                .Where(s => s.Key.StartsWith("Sms.") && s.Key != AppSettingKeys.SmsLastResult)
                .ToListAsync(cancellationToken);

            var savedKey = existing.FirstOrDefault(s => s.Key == AppSettingKeys.SmsApiKey)?.Value ?? string.Empty;
            var keyAfterSave = request.ClearApiKey ? string.Empty : apiKey.Length > 0 ? apiKey : savedKey;
            if (request.Enabled && (clientId.Length == 0 || sender.Length == 0 || keyAfterSave.Length == 0))
                return Result.Failure<AdminSmsSettingsDto>("Fill in the account id, API key and sender before switching SMS on");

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

            Set(AppSettingKeys.SmsEnabled, request.Enabled ? "true" : "false");
            Set(AppSettingKeys.SmsClientId, clientId);
            Set(AppSettingKeys.SmsSender, sender);
            Set(AppSettingKeys.SmsUseSandbox, request.UseSandbox ? "true" : "false");
            Set(AppSettingKeys.SmsOtpTemplate, template);
            if (request.ClearApiKey)
                Set(AppSettingKeys.SmsApiKey, string.Empty);
            else if (apiKey.Length > 0)
                Set(AppSettingKeys.SmsApiKey, apiKey);

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<AdminSmsSettingsDto>($"Failed to save SMS settings: {saveResult.ErrorMessage}");

            return Result.Success(await BuildDtoAsync(cancellationToken));
        }

        public async Task<Result<AdminSmsSettingsDto>> Handle(SendTestSmsCommand request, CancellationToken cancellationToken)
        {
            if (SmsPhoneNumber.ToInternational(request.MobileNumber) == null)
                return Result.Failure<AdminSmsSettingsDto>("Enter a valid mobile number, e.g. 01012345678");

            var code = Random.Shared.Next(100000, 999999).ToString();
            var sent = await _smsService.SendActivationCodeAsync(request.MobileNumber, code, cancellationToken);
            if (!sent.Sent)
                return Result.Failure<AdminSmsSettingsDto>($"Test SMS was not sent: {sent.Error}");

            return Result.Success(await BuildDtoAsync(cancellationToken));
        }

        private async Task<AdminSmsSettingsDto> BuildDtoAsync(CancellationToken cancellationToken)
        {
            var settings = await SmsSettings.LoadAsync(_context, cancellationToken);
            var rows = await _context.AppSettings
                .AsNoTracking()
                .Where(s => s.Key.StartsWith("Sms."))
                .Select(s => new { s.Key, s.Value, s.UpdatedAt, s.UpdatedBy })
                .ToListAsync(cancellationToken);
            var lastEdit = rows
                .Where(r => r.Key != AppSettingKeys.SmsLastResult)
                .OrderByDescending(r => r.UpdatedAt)
                .FirstOrDefault();
            var lastResult = rows.FirstOrDefault(r => r.Key == AppSettingKeys.SmsLastResult)?.Value;

            return new AdminSmsSettingsDto
            {
                Enabled = settings.Enabled,
                ClientId = settings.ClientId,
                HasApiKey = settings.ApiKey.Length > 0,
                ApiKeyHint = settings.ApiKey.Length >= 4 ? settings.ApiKey[^4..] : null,
                Sender = settings.Sender,
                UseSandbox = settings.UseSandbox,
                OtpTemplate = settings.OtpTemplate,
                IsConfigured = settings.IsConfigured,
                LastResult = string.IsNullOrWhiteSpace(lastResult) ? null : lastResult,
                UpdatedAt = lastEdit?.UpdatedAt,
                UpdatedBy = lastEdit?.UpdatedBy
            };
        }
    }
}
