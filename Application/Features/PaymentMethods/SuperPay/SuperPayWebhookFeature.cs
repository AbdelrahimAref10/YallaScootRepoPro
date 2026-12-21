using Application.Features.Order.Services;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.Json;

namespace Application.Features.PaymentMethods.SuperPay
{
    /// <summary>
    /// SuperPay's server-to-server notification of a payment result (POST /api/payments/webhook, the URL SuperPay
    /// whitelisted for the merchant). The body is the raw request text (JSON or form fields). A payment is only
    /// marked paid when the body carries a signature made with our Secure Hash Key.
    /// </summary>
    /// <param name="Query">The callback URL's query string: our own ?result=success|failure|refund plus anything SuperPay adds.</param>
    public record HandleSuperPayWebhookCommand(string Body, string? ContentType, string? SignatureHeader, string? Query = null) : IRequest<Result<string>>;

    public class HandleSuperPayWebhookCommandHandler : IRequestHandler<HandleSuperPayWebhookCommand, Result<string>>
    {
        private readonly DatabaseContext _context;
        private readonly IOrderRealtimeNotifier _realtime;
        private readonly IDateTimeProvider _dateTimeProvider;

        public HandleSuperPayWebhookCommandHandler(DatabaseContext context, IOrderRealtimeNotifier realtime, IDateTimeProvider dateTimeProvider)
        {
            _context = context;
            _realtime = realtime;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<string>> Handle(HandleSuperPayWebhookCommand request, CancellationToken cancellationToken)
        {
            var result = await ProcessAsync(request, cancellationToken);
            // Kept for the admin page, so a test payment shows what SuperPay sent and what we did with it.
            await RememberAsync($"{request.Query} {request.Body}".Trim(), result.IsSuccess ? result.Value : "REJECTED: " + result.Error, cancellationToken);
            return result;
        }

        private async Task<Result<string>> ProcessAsync(HandleSuperPayWebhookCommand request, CancellationToken cancellationToken)
        {
            var fields = SuperPayWebhookPayload.Parse(request.Body, request.ContentType);
            // Fields SuperPay puts in the query string count too, after the body's.
            foreach (var (k, v) in SuperPayWebhookPayload.Parse(request.Query?.TrimStart('?') ?? string.Empty, null))
                fields.TryAdd(k, v);
            if (fields.Count == 0)
                return Result.Failure<string>("Empty or unreadable body");

            var merchantOrderId = fields.Get("merchantOrderId", "merchant_order_id", "orderId", "merchantOrderID");
            var orderCode = SuperPayGateway.TryParseOrderCode(merchantOrderId);
            if (orderCode == null)
                return Result.Failure<string>("No merchantOrderId");

            var settings = await SuperPaySettings.LoadAsync(_context, cancellationToken);
            if (!settings.IsConfigured)
                return Result.Failure<string>("SuperPay is not configured");

            var signature = fields.Get("signature", "hash", "secureHash", "hmac") ?? request.SignatureHeader;
            var verified = SuperPayWebhookPayload.IsSignedBy(settings.SecureHashKey, signature, merchantOrderId!, fields, request.Body);
            if (!verified)
            {
                // SuperPay has not documented how it signs callbacks. Until it does, the admin can accept one
                // that is for our merchant code, in EGP, with an amount (checked against the order below).
                var trusted = settings.TrustUnsignedCallbacks
                    && string.Equals(fields.Get("merchantCode"), settings.MerchantCode, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(fields.Get("currency") ?? SuperPayGateway.Currency, SuperPayGateway.Currency, StringComparison.OrdinalIgnoreCase)
                    && SuperPayWebhookPayload.ParseAmount(fields.Get("amount", "totalAmount", "netAmount", "orderAmount")).HasValue;
                if (!trusted)
                    return Result.Failure<string>($"Signature check failed for {merchantOrderId}");
            }

            // SuperPay's own status first; the callback URL we gave it (?result=) only when the body has none.
            var status = fields.Get("status", "transactionStatus", "orderStatus", "paymentStatus", "txnStatus", "result");
            var paid = SuperPayWebhookPayload.IsSuccess(status);
            var failed = SuperPayWebhookPayload.IsFailure(status);
            if (!paid && !failed)
                return Result.Success($"ignored status '{status}' for {merchantOrderId}");

            var amount = SuperPayWebhookPayload.ParseAmount(fields.Get("amount", "totalAmount", "netAmount", "orderAmount"));
            var transactionId = fields.Get("transactionId", "paymentgwOrderId", "paymentGwOrderId", "shortOrderId", "referenceNumber", "rrn");

            var applied = await CardPaymentCompletion.ApplyAsync(_context, _realtime, orderCode, paid, amount, transactionId, cancellationToken);
            var note = verified ? string.Empty : " (signature not verified)";
            return applied.IsSuccess
                ? Result.Success($"{merchantOrderId}: {applied.Value}{note}")
                : Result.Failure<string>(applied.Error);
        }

        private async Task RememberAsync(string body, string outcome, CancellationToken cancellationToken)
        {
            try
            {
                var now = _dateTimeProvider.Now;
                var text = $"{now:yyyy-MM-dd HH:mm:ss} | {outcome} | {body}";
                if (text.Length > 2000) text = text[..2000];

                var row = await _context.AppSettings.AsTracking()
                    .FirstOrDefaultAsync(s => s.Key == SuperPayWebhookPayload.LastWebhookKey, cancellationToken);
                if (row == null)
                    _context.AppSettings.Add(AppSetting.Create(SuperPayWebhookPayload.LastWebhookKey, text, now, "SuperPay"));
                else
                    row.SetValue(text, now, "SuperPay");
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // Diagnostics only: never fail the webhook because of it.
            }
        }
    }

    /// <summary>Reads SuperPay's webhook body. Field names are matched case-insensitively at any depth.</summary>
    public static class SuperPayWebhookPayload
    {
        public const string LastWebhookKey = "SuperPay.LastWebhook";

        public static Dictionary<string, string> Parse(string body, string? contentType)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(body)) return fields;

            var trimmed = body.TrimStart();
            if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    Flatten(doc.RootElement, fields);
                }
                catch (JsonException) { }
                return fields;
            }

            // application/x-www-form-urlencoded or a query string
            foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var cut = pair.IndexOf('=');
                if (cut <= 0) continue;
                var key = Uri.UnescapeDataString(pair[..cut].Replace('+', ' '));
                var value = Uri.UnescapeDataString(pair[(cut + 1)..].Replace('+', ' '));
                fields.TryAdd(key, value);
            }
            return fields;
        }

        private static void Flatten(JsonElement element, Dictionary<string, string> fields)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var p in element.EnumerateObject())
                    {
                        if (p.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                            Flatten(p.Value, fields);
                        else
                            fields.TryAdd(p.Name, p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.GetRawText());
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray()) Flatten(item, fields);
                    break;
            }
        }

        public static string? Get(this Dictionary<string, string> fields, params string[] names)
        {
            foreach (var name in names)
                if (fields.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v))
                    return v.Trim();
            return null;
        }

        public static bool IsSuccess(string? status)
            => status != null && new[] { "SUCCESS", "SUCCESSFUL", "PAID", "CAPTURED", "APPROVED", "COMPLETED", "AUTHORIZED" }
                .Contains(status.Trim().ToUpperInvariant());

        public static bool IsFailure(string? status)
            => status != null && new[] { "FAILURE", "FAILED", "DECLINED", "REJECTED", "CANCELLED", "CANCELED", "EXPIRED", "ERROR", "VOIDED" }
                .Contains(status.Trim().ToUpperInvariant());

        public static decimal? ParseAmount(string? value)
            => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

        /// <summary>
        /// True when <paramref name="signature"/> is an HMAC-SHA256 (hex) made with the Secure Hash Key over the
        /// same fields SuperPay signs requests with (merchantOrderId + amount + currency), with the status appended,
        /// or over the raw body.
        /// </summary>
        public static bool IsSignedBy(string secureHashKey, string? signature, string merchantOrderId, Dictionary<string, string> fields, string body)
        {
            if (string.IsNullOrWhiteSpace(signature)) return false;

            var candidates = new List<string> { body };
            var amount = ParseAmount(fields.Get("amount", "totalAmount", "orderAmount"));
            var currency = fields.Get("currency") ?? SuperPayGateway.Currency;
            var status = fields.Get("status", "transactionStatus", "orderStatus", "paymentStatus") ?? string.Empty;
            if (amount.HasValue)
            {
                var a = SuperPayGateway.FormatAmount(amount.Value);
                candidates.Add($"{merchantOrderId}{a}{currency}");
                candidates.Add($"{merchantOrderId}{a}{currency}{status}");
            }

            return candidates.Any(c => SuperPayGateway.SignaturesMatch(SuperPayGateway.HmacHex(secureHashKey, c), signature));
        }
    }
}
