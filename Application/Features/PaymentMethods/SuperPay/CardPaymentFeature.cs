using Application.Features.Order.Common;
using Application.Features.Order.Services;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Domain.Services;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.SuperPay
{
    /// <summary>Customer app: a SuperPay checkout page for one payment attempt.</summary>
    public class CardPaymentLinkDto
    {
        public int OrderId { get; set; }
        /// <summary>Open in a webview. It ends on <see cref="ReturnUrl"/>.</summary>
        public string PaymentUrl { get; set; } = string.Empty;
        /// <summary>The webview closes when it reaches an address starting with this.</summary>
        public string ReturnUrl { get; set; } = string.Empty;
        public string MerchantOrderId { get; set; } = string.Empty;
    }

    /// <summary>Customer app: the payment state of one order. Pending=0, Paid=1, Failed=2, Refunded=3.</summary>
    public class CardPaymentStatusDto
    {
        public int OrderId { get; set; }
        public PaymentState State { get; set; }
        public bool IsPaid { get; set; }
    }

    /// <summary>Customer: a new SuperPay checkout for an unpaid card order of his (pay again after a failure or a closed page).</summary>
    public record StartCardPaymentCommand : IRequest<Result<CardPaymentLinkDto>>
    {
        public int OrderId { get; set; }
        /// <summary>"AR" or "EN" (checkout page language).</summary>
        public string? Language { get; set; }
    }

    /// <summary>Customer: has the card payment of this order of his gone through? (The webhook decides; the app asks after the checkout page.)</summary>
    public record GetCardPaymentStatusQuery(int OrderId) : IRequest<Result<CardPaymentStatusDto>>;

    public class CardPaymentHandler :
        IRequestHandler<StartCardPaymentCommand, Result<CardPaymentLinkDto>>,
        IRequestHandler<GetCardPaymentStatusQuery, Result<CardPaymentStatusDto>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly SuperPayUrls _urls;

        public CardPaymentHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider, SuperPayUrls urls)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
            _urls = urls;
        }

        public async Task<Result<CardPaymentLinkDto>> Handle(StartCardPaymentCommand request, CancellationToken cancellationToken)
        {
            var order = await FindCustomerOrderAsync(request.OrderId, cancellationToken);
            if (order == null)
                return Result.Failure<CardPaymentLinkDto>("Order not found or access denied");
            if (order.OrderState == OrderState.Cancelled)
                return Result.Failure<CardPaymentLinkDto>("Order is cancelled and can no longer be paid");

            var payment = order.OrderPayments.FirstOrDefault();
            if (payment == null || payment.PaymentMethodId != (int)PaymentMethod.Card)
                return Result.Failure<CardPaymentLinkDto>("This order is not paid by card");
            if (payment.State == PaymentState.Paid)
                return Result.Failure<CardPaymentLinkDto>("This order is already paid");
            if (payment.State == PaymentState.Refunded)
                return Result.Failure<CardPaymentLinkDto>("This order's payment was refunded");

            var settings = await SuperPaySettings.LoadAsync(_context, cancellationToken);
            if (!settings.IsConfigured)
                return Result.Failure<CardPaymentLinkDto>(CardCheckout.NotConfiguredMessage);

            return Result.Success(CardCheckout.Build(settings, _urls, order.OrderId, order.OrderCode, payment.Total,
                order.CustomerId, request.Language, _dateTimeProvider.Now.ToUniversalTime()));
        }

        public async Task<Result<CardPaymentStatusDto>> Handle(GetCardPaymentStatusQuery request, CancellationToken cancellationToken)
        {
            var order = await FindCustomerOrderAsync(request.OrderId, cancellationToken);
            if (order == null)
                return Result.Failure<CardPaymentStatusDto>("Order not found or access denied");

            var state = order.OrderPayments.FirstOrDefault()?.State ?? PaymentState.Pending;
            return Result.Success(new CardPaymentStatusDto
            {
                OrderId = order.OrderId,
                State = state,
                IsPaid = state == PaymentState.Paid
            });
        }

        private async Task<Domain.Models.Order?> FindCustomerOrderAsync(int orderId, CancellationToken cancellationToken)
        {
            if (_userSession.UserId <= 0) return null;

            var customerId = await _context.Customers
                .Where(c => c.UserId == _userSession.UserId)
                .Select(c => (int?)c.CustomerId)
                .FirstOrDefaultAsync(cancellationToken);
            if (customerId == null) return null;

            return await _context.Orders
                .AsNoTracking()
                .Include(o => o.OrderPayments)
                .FirstOrDefaultAsync(o => o.OrderId == orderId && o.CustomerId == customerId, cancellationToken);
        }
    }

    public static class CardCheckout
    {
        public const string NotConfiguredMessage = "Card payment is not available right now. Please choose another payment method.";

        public static CardPaymentLinkDto Build(
            SuperPaySettings settings,
            SuperPayUrls urls,
            int orderId,
            string orderCode,
            decimal amount,
            int customerId,
            string? language,
            DateTime utcNow)
        {
            var merchantOrderId = SuperPayGateway.NewMerchantOrderId(orderCode, utcNow);
            var returnUrl = urls.ReturnUrl(orderId);
            var lang = string.Equals(language, "ar", StringComparison.OrdinalIgnoreCase) ? "AR" : "EN";

            return new CardPaymentLinkDto
            {
                OrderId = orderId,
                MerchantOrderId = merchantOrderId,
                ReturnUrl = urls.BaseUrl + SuperPayUrls.ReturnPath,
                PaymentUrl = SuperPayGateway.BuildCheckoutUrl(settings, merchantOrderId, amount, $"customer{customerId}", lang, returnUrl, urls.WebhookUrl)
            };
        }
    }

    /// <summary>
    /// Applies a payment result SuperPay reported for an order (webhook). Paid: the payment row, the cancellation
    /// debt it carried, the treasury and the company ledger, once. Failed: the row is marked failed while still
    /// pending, so the customer can pay again from the app.
    /// </summary>
    public static class CardPaymentCompletion
    {
        public static async Task<Result<string>> ApplyAsync(
            DatabaseContext context,
            IOrderRealtimeNotifier realtime,
            string orderCode,
            bool paid,
            decimal? amount,
            string? transactionId,
            CancellationToken cancellationToken)
        {
            const string actor = "SuperPay";

            var order = await context.Orders
                .AsTracking()
                .Include(o => o.OrderPayments)
                .FirstOrDefaultAsync(o => o.OrderCode == orderCode, cancellationToken);
            if (order == null)
                return Result.Failure<string>($"Order {orderCode} not found");

            var payment = order.OrderPayments.FirstOrDefault();
            if (payment == null || payment.PaymentMethodId != (int)PaymentMethod.Card)
                return Result.Failure<string>($"Order {orderCode} is not a card order");

            if (payment.State == PaymentState.Paid)
                return Result.Success("already paid");

            if (!paid)
            {
                if (payment.State == PaymentState.Pending)
                {
                    payment.MarkAsFailed(actor);
                    await context.SaveChangesAsync(cancellationToken);
                }
                return Result.Success("marked failed");
            }

            if (amount.HasValue && decimal.Round(amount.Value, 2) != decimal.Round(payment.Total, 2))
                return Result.Failure<string>($"Paid amount {amount} does not match order total {payment.Total} for {orderCode}");

            payment.MarkAsPaid(actor);

            await CancellationDebtHelper.MarkUnderPaymentFeesAsPaidAsync(context, order.OrderId, cancellationToken);

            context.CompanyTreasuries.Add(TreasuryService.CreateCardPaymentRecord(payment.Total, order.OrderCode, transactionId, actor));

            try
            {
                order.BuildOnlinePaymentCapturedLedgerLines(actor);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return Result.Failure<string>(ex.Message);
            }

            // Paid after the order was cancelled (the customer cancelled with the checkout still open):
            // the whole amount is owed back, like a paid card order that is cancelled.
            var cancelled = order.OrderState == OrderState.Cancelled;
            if (cancelled)
            {
                if (!await context.RefundablePaypalAmounts.AnyAsync(r => r.OrderId == order.OrderId, cancellationToken))
                    context.RefundablePaypalAmounts.Add(Domain.Models.RefundablePaypalAmount.Create(
                        order.CustomerId, order.OrderId, order.OrderTotal, 0, actor, order.PreviousDebt));
                payment.MarkAsRefunded(actor);
            }

            await context.SaveChangesAsync(cancellationToken);

            if (cancelled)
            {
                await realtime.NotifyAsync(
                    order.OrderId,
                    "Card payment on a cancelled order",
                    $"Order #{order.OrderCode} was paid by card after it was cancelled. Refund it to the customer.",
                    NotificationType.OrderUpdated,
                    notifyMerchants: false,
                    cancellationToken: cancellationToken,
                    titleAr: "دفع بالكارت لطلب ملغي",
                    messageAr: $"الطلب #{order.OrderCode} اتدفع بالكارت بعد ما اتلغى. رجّع المبلغ للعميل.");
                return Result.Success("paid after cancel, refund pending");
            }

            await realtime.NotifyAsync(
                order.OrderId,
                "Card payment completed",
                $"Card payment received for order #{order.OrderCode}.",
                NotificationType.OrderUpdated,
                cancellationToken: cancellationToken,
                titleAr: "تم الدفع بالكارت",
                messageAr: $"اتدفع الطلب #{order.OrderCode} بالكارت.");

            return Result.Success("marked paid");
        }
    }
}
