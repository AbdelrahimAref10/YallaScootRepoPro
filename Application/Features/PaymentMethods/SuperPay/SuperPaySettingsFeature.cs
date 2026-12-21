using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.SuperPay
{
    /// <summary>Admin: the SuperPay gateway settings. The two secrets are never sent back, only whether they are set.</summary>
    public class AdminSuperPaySettingsDto
    {
        public string MerchantCode { get; set; } = string.Empty;
        public bool HasApiKey { get; set; }
        /// <summary>Last 4 characters of the API key, to tell which key is saved.</summary>
        public string? ApiKeyHint { get; set; }
        public bool HasSecureHashKey { get; set; }
        public string BaseUrl { get; set; } = SuperPaySettings.DefaultBaseUrl;
        /// <summary>"THREE_DS" or "AUTH_AND_CAP".</summary>
        public string PaymentMode { get; set; } = SuperPaySettings.DefaultPaymentMode;
        /// <summary>Accept callbacks whose signature cannot be verified when merchant code, currency and amount match.</summary>
        public bool TrustUnsignedCallbacks { get; set; }
        /// <summary>Merchant code, API key and Secure Hash Key are all set: card payments can start.</summary>
        public bool IsConfigured { get; set; }
        /// <summary>The address to give SuperPay as the webhook (must be whitelisted on their side).</summary>
        public string WebhookUrl { get; set; } = string.Empty;
        /// <summary>The last webhook SuperPay sent: time | what we did | body (cut at 2000 characters). Null before the first one.</summary>
        public string? LastWebhook { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }

    public record GetSuperPaySettingsQuery : IRequest<Result<AdminSuperPaySettingsDto>>;

    /// <summary>
    /// Admin: saves the SuperPay settings. An empty ApiKey / SecureHashKey keeps the saved one
    /// (the page never receives them); ClearSecrets wipes both.
    /// </summary>
    public record UpdateSuperPaySettingsCommand : IRequest<Result<AdminSuperPaySettingsDto>>
    {
        public string MerchantCode { get; set; } = string.Empty;
        public string? ApiKey { get; set; }
        public string? SecureHashKey { get; set; }
        public string? BaseUrl { get; set; }
        public string? PaymentMode { get; set; }
        /// <summary>Null keeps the saved value.</summary>
        public bool? TrustUnsignedCallbacks { get; set; }
        public bool ClearSecrets { get; set; }
    }

    public class SuperPaySettingsHandler :
        IRequestHandler<GetSuperPaySettingsQuery, Result<AdminSuperPaySettingsDto>>,
        IRequestHandler<UpdateSuperPaySettingsCommand, Result<AdminSuperPaySettingsDto>>
    {
        private const int MaxLength = 500;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly SuperPayUrls _urls;

        public SuperPaySettingsHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider, SuperPayUrls urls)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
            _urls = urls;
        }

        public async Task<Result<AdminSuperPaySettingsDto>> Handle(GetSuperPaySettingsQuery request, CancellationToken cancellationToken)
            => Result.Success(await BuildDtoAsync(cancellationToken));

        public async Task<Result<AdminSuperPaySettingsDto>> Handle(UpdateSuperPaySettingsCommand request, CancellationToken cancellationToken)
        {
            var merchantCode = request.MerchantCode?.Trim() ?? string.Empty;
            var apiKey = request.ApiKey?.Trim() ?? string.Empty;
            var hashKey = request.SecureHashKey?.Trim() ?? string.Empty;
            var baseUrl = request.BaseUrl?.Trim().TrimEnd('/') ?? string.Empty;
            var mode = string.IsNullOrWhiteSpace(request.PaymentMode) ? SuperPaySettings.DefaultPaymentMode : request.PaymentMode.Trim().ToUpperInvariant();

            if (new[] { merchantCode, apiKey, hashKey, baseUrl }.Any(v => v.Length > MaxLength))
                return Result.Failure<AdminSuperPaySettingsDto>($"Each value must not exceed {MaxLength} characters");
            if (!SuperPaySettings.PaymentModes.Contains(mode))
                return Result.Failure<AdminSuperPaySettingsDto>("Payment mode must be THREE_DS or AUTH_AND_CAP");
            if (baseUrl.Length > 0
                && (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
                return Result.Failure<AdminSuperPaySettingsDto>("SuperPay address must be an https:// URL");

            var now = _dateTimeProvider.Now;
            var actor = _userSession.UserName ?? "System";

            var existing = await _context.AppSettings
                .AsTracking()
                .Where(s => s.Key.StartsWith("SuperPay.") && s.Key != SuperPayWebhookPayload.LastWebhookKey)
                .ToListAsync(cancellationToken);

            void Set(string key, string value)
            {
                var row = existing.FirstOrDefault(s => s.Key == key);
                if (row == null)
                    _context.AppSettings.Add(AppSetting.Create(key, value, now, actor));
                else if (row.Value != value)
                    row.SetValue(value, now, actor);
            }

            Set(AppSettingKeys.SuperPayMerchantCode, merchantCode);
            Set(AppSettingKeys.SuperPayBaseUrl, baseUrl);
            Set(AppSettingKeys.SuperPayPaymentMode, mode);
            if (request.TrustUnsignedCallbacks.HasValue)
                Set(AppSettingKeys.SuperPayTrustUnsignedCallbacks, request.TrustUnsignedCallbacks.Value ? "true" : "false");

            if (request.ClearSecrets)
            {
                Set(AppSettingKeys.SuperPayApiKey, string.Empty);
                Set(AppSettingKeys.SuperPaySecureHashKey, string.Empty);
            }
            else
            {
                if (apiKey.Length > 0) Set(AppSettingKeys.SuperPayApiKey, apiKey);
                if (hashKey.Length > 0) Set(AppSettingKeys.SuperPaySecureHashKey, hashKey);
            }

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<AdminSuperPaySettingsDto>($"Failed to save SuperPay settings: {saveResult.ErrorMessage}");

            return Result.Success(await BuildDtoAsync(cancellationToken));
        }

        private async Task<AdminSuperPaySettingsDto> BuildDtoAsync(CancellationToken cancellationToken)
        {
            var settings = await SuperPaySettings.LoadAsync(_context, cancellationToken);
            var last = await _context.AppSettings
                .AsNoTracking()
                .Where(s => s.Key.StartsWith("SuperPay.") && s.Key != SuperPayWebhookPayload.LastWebhookKey)
                .OrderByDescending(s => s.UpdatedAt)
                .Select(s => new { s.UpdatedAt, s.UpdatedBy })
                .FirstOrDefaultAsync(cancellationToken);

            return new AdminSuperPaySettingsDto
            {
                MerchantCode = settings.MerchantCode,
                HasApiKey = settings.ApiKey.Length > 0,
                ApiKeyHint = settings.ApiKey.Length >= 4 ? $"…{settings.ApiKey[^4..]}" : null,
                HasSecureHashKey = settings.SecureHashKey.Length > 0,
                BaseUrl = settings.BaseUrl,
                PaymentMode = settings.PaymentMode,
                TrustUnsignedCallbacks = settings.TrustUnsignedCallbacks,
                IsConfigured = settings.IsConfigured,
                WebhookUrl = _urls.WebhookUrl,
                LastWebhook = await _context.AppSettings.AsNoTracking()
                    .Where(s => s.Key == SuperPayWebhookPayload.LastWebhookKey)
                    .Select(s => s.Value)
                    .FirstOrDefaultAsync(cancellationToken),
                UpdatedAt = last?.UpdatedAt,
                UpdatedBy = last?.UpdatedBy
            };
        }
    }
}
