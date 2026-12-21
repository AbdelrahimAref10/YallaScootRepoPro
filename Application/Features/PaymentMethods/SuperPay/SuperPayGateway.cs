using Domain.Models;
using Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Application.Features.PaymentMethods.SuperPay
{
    /// <summary>The SuperPay values the admin saved (VO_AppSetting "SuperPay.*").</summary>
    public sealed record SuperPaySettings(
        string MerchantCode,
        string ApiKey,
        string SecureHashKey,
        string BaseUrl,
        string PaymentMode,
        bool TrustUnsignedCallbacks = false)
    {
        public const string DefaultBaseUrl = "https://merchant.super-pay.com";
        public const string DefaultPaymentMode = "THREE_DS";
        public static readonly string[] PaymentModes = { "THREE_DS", "AUTH_AND_CAP" };

        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(MerchantCode)
            && !string.IsNullOrWhiteSpace(ApiKey)
            && !string.IsNullOrWhiteSpace(SecureHashKey);

        public static async Task<SuperPaySettings> LoadAsync(DatabaseContext context, CancellationToken cancellationToken)
        {
            var keys = new[]
            {
                AppSettingKeys.SuperPayMerchantCode,
                AppSettingKeys.SuperPayApiKey,
                AppSettingKeys.SuperPaySecureHashKey,
                AppSettingKeys.SuperPayBaseUrl,
                AppSettingKeys.SuperPayPaymentMode,
                AppSettingKeys.SuperPayTrustUnsignedCallbacks
            };

            var values = await context.AppSettings
                .AsNoTracking()
                .Where(s => keys.Contains(s.Key))
                .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

            string Get(string key) => values.TryGetValue(key, out var v) ? v.Trim() : string.Empty;

            var baseUrl = Get(AppSettingKeys.SuperPayBaseUrl);
            var mode = Get(AppSettingKeys.SuperPayPaymentMode);

            return new SuperPaySettings(
                Get(AppSettingKeys.SuperPayMerchantCode),
                Get(AppSettingKeys.SuperPayApiKey),
                Get(AppSettingKeys.SuperPaySecureHashKey),
                string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.TrimEnd('/'),
                PaymentModes.Contains(mode) ? mode : DefaultPaymentMode,
                string.Equals(Get(AppSettingKeys.SuperPayTrustUnsignedCallbacks), "true", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// SuperPay hosted checkout ("URL integration" in the merchant portal's Developers tab): the request JSON is
    /// base64url-encoded into https://merchant.super-pay.com/sp/pay/{encoded}. The app opens that page in a
    /// webview; SuperPay then calls the webhook whitelisted for the merchant (https://yallascoot.com/api/payments/webhook)
    /// and sends the customer to the redirection URL.
    /// </summary>
    public static class SuperPayGateway
    {
        public const string Currency = "EGP";

        /// <summary>
        /// One merchantOrderId per payment attempt (SuperPay requires it unique per transaction):
        /// "{OrderCode}_{unix seconds}". <see cref="TryParseOrderCode"/> gets the order back from it.
        /// </summary>
        public static string NewMerchantOrderId(string orderCode, DateTime utcNow)
            => $"{orderCode}_{new DateTimeOffset(utcNow, TimeSpan.Zero).ToUnixTimeSeconds()}";

        public static string? TryParseOrderCode(string? merchantOrderId)
        {
            if (string.IsNullOrWhiteSpace(merchantOrderId)) return null;
            var cut = merchantOrderId.LastIndexOf('_');
            return cut > 0 ? merchantOrderId[..cut] : merchantOrderId;
        }

        /// <summary>"1000.00": the amount as SuperPay signs it.</summary>
        public static string FormatAmount(decimal amount)
            => decimal.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture);

        /// <summary>
        /// Request signature: HMAC-SHA256 of merchantOrderId + amount (2 decimals) + currency with the Secure Hash Key,
        /// lower-case hex (portal example: "merchantOrderId01" + "1000.00" + "EGP").
        /// </summary>
        public static string Sign(string secureHashKey, string merchantOrderId, decimal amount, string currency = Currency)
            => HmacHex(secureHashKey, $"{merchantOrderId}{FormatAmount(amount)}{currency}");

        public static string HmacHex(string key, string message)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(message))).ToLowerInvariant();
        }

        /// <summary>Constant-time, case-insensitive comparison of two hex signatures.</summary>
        public static bool SignaturesMatch(string? expected, string? actual)
        {
            if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(actual)) return false;
            var a = Encoding.ASCII.GetBytes(expected.Trim().ToLowerInvariant());
            var b = Encoding.ASCII.GetBytes(actual.Trim().ToLowerInvariant());
            return CryptographicOperations.FixedTimeEquals(a, b);
        }

        /// <summary>Builds the hosted checkout URL for one payment attempt.</summary>
        public static string BuildCheckoutUrl(
            SuperPaySettings settings,
            string merchantOrderId,
            decimal amount,
            string? clientId,
            string language,
            string returnUrl,
            string webhookUrl)
        {
            var request = new CheckoutRequest
            {
                Merchant = new MerchantPart { Code = settings.MerchantCode, ApiKey = settings.ApiKey },
                Order = new OrderPart
                {
                    MerchantOrderId = merchantOrderId,
                    Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
                    Currency = Currency
                },
                Signature = Sign(settings.SecureHashKey, merchantOrderId, amount),
                ClientId = clientId,
                RedirectionURL = returnUrl,
                DefaultPaymentMode = settings.PaymentMode,
                MerchantLanguage = language == "AR" ? "AR" : "EN",
                // Server-to-server notifications (the portal's "Callbacks Configuration"): they go to the webhook,
                // never to the customer's return page.
                CallbackConfig = new CallbackPart
                {
                    SuccessCallbackUrls = new[] { AppendQuery(webhookUrl, "result=success") },
                    FailureCallbackUrls = new[] { AppendQuery(webhookUrl, "result=failure") },
                    RefundCallbackUrls = new[] { AppendQuery(webhookUrl, "result=refund") }
                }
            };

            var json = JsonSerializer.Serialize(request, JsonOptions);
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');

            return $"{settings.BaseUrl}/sp/pay/{encoded}";
        }

        private static string AppendQuery(string url, string query)
            => url + (url.Contains('?') ? "&" : "?") + query;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private sealed class CheckoutRequest
        {
            public MerchantPart Merchant { get; set; } = new();
            public OrderPart Order { get; set; } = new();
            public string Signature { get; set; } = string.Empty;
            public string? ClientId { get; set; }
            [JsonPropertyName("redirectionURL")]
            public string? RedirectionURL { get; set; }
            public string? DefaultPaymentMode { get; set; }
            public string? MerchantLanguage { get; set; }
            public CallbackPart? CallbackConfig { get; set; }
        }

        private sealed class MerchantPart
        {
            public string Code { get; set; } = string.Empty;
            public string ApiKey { get; set; } = string.Empty;
        }

        private sealed class OrderPart
        {
            public string MerchantOrderId { get; set; } = string.Empty;
            public decimal Amount { get; set; }
            public string Currency { get; set; } = string.Empty;
        }

        private sealed class CallbackPart
        {
            public string[] SuccessCallbackUrls { get; set; } = Array.Empty<string>();
            public string[] FailureCallbackUrls { get; set; } = Array.Empty<string>();
            public string[] RefundCallbackUrls { get; set; } = Array.Empty<string>();
        }
    }
}
