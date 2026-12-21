using Application.Features.Order.Services;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Order.Command.MarkOrderMoneyRefundedCommand
{
    /// <summary>
    /// Admin confirms the card refund was completed ("تم الرد" / Mark as refunded).
    /// Sets <c>MoneyRefunded = true</c> and marks pending <c>RefundablePaypalAmount</c> as Success.
    /// </summary>
    public record MarkOrderMoneyRefundedCommand : IRequest<Result<bool>>
    {
        public int OrderId { get; set; }
    }

    public class MarkOrderMoneyRefundedCommandHandler : IRequestHandler<MarkOrderMoneyRefundedCommand, Result<bool>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IOrderRealtimeNotifier _realtime;

        public MarkOrderMoneyRefundedCommandHandler(
            DatabaseContext context,
            IUserSession userSession,
            IOrderRealtimeNotifier realtime)
        {
            _context = context;
            _userSession = userSession;
            _realtime = realtime;
        }

        public async Task<Result<bool>> Handle(MarkOrderMoneyRefundedCommand request, CancellationToken cancellationToken)
        {
            var order = await _context.Orders
                .AsTracking()
                .FirstOrDefaultAsync(o => o.OrderId == request.OrderId, cancellationToken);

            if (order == null)
            {
                return Result.Failure<bool>($"Order with ID {request.OrderId} not found");
            }

            if (order.MoneyRefunded)
            {
                return Result.Failure<bool>("Money is already marked as refunded for this order");
            }

            if (order.PaymentMethodId != (int)PaymentMethod.Card)
            {
                return Result.Failure<bool>("Only card orders require an admin refund confirmation");
            }

            var refundable = await _context.RefundablePaypalAmounts
                .AsTracking()
                .FirstOrDefaultAsync(r => r.OrderId == order.OrderId, cancellationToken);

            if (refundable == null)
            {
                return Result.Failure<bool>("No refundable card amount found for this order");
            }

            if (refundable.State == RefundState.Success)
            {
                order.MarkMoneyRefunded(_userSession.UserName ?? "Admin");
                await _context.SaveChangesAsync(cancellationToken);
                await _realtime.NotifyAsync(
                    order.OrderId,
                    "Refund confirmed",
                    $"Card refund was confirmed for order #{order.OrderCode}.",
                    NotificationType.OrderUpdated,
                    cancellationToken: cancellationToken,
                    titleAr: "تم تأكيد الاسترداد",
                    messageAr: $"اتأكد استرداد مبلغ الكارت للطلب #{order.OrderCode}.");
                return Result.Success(true);
            }

            if (refundable.State == RefundState.Failed)
            {
                return Result.Failure<bool>("Refundable card amount is marked as Failed");
            }

            refundable.MarkAsSuccess(_userSession.UserName ?? "Admin");
            order.MarkMoneyRefunded(_userSession.UserName ?? "Admin");

            await _context.SaveChangesAsync(cancellationToken);

            await _realtime.NotifyAsync(
                order.OrderId,
                "Refund confirmed",
                $"Card refund was confirmed for order #{order.OrderCode}.",
                NotificationType.OrderUpdated,
                cancellationToken: cancellationToken,
                titleAr: "تم تأكيد الاسترداد",
                messageAr: $"اتأكد استرداد مبلغ الكارت للطلب #{order.OrderCode}.");

            return Result.Success(true);
        }
    }
}
