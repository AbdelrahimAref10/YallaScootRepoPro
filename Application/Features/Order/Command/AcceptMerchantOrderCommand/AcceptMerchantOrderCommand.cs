using Application.Common;
using Application.Features.Order.Common;
using Application.Features.Order.Services;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Order.Command.AcceptMerchantOrderCommand
{
    public record AcceptMerchantOrderCommand : IRequest<Result<bool>>
    {
        public int OrderId { get; set; }

        /// <summary>
        /// Vehicle IDs this merchant confirms. Unchecked vehicles on this merchant are declined
        /// and stay on the order until admin replaces or removes them.
        /// </summary>
        public List<int>? ConfirmedVehicleIds { get; set; }
    }

    /// <summary>
    /// The admin confirms vehicles for a merchant, as if from the merchant portal (e.g. the merchant answered
    /// by phone). The vehicles count as confirmed by that merchant; the notification says the admin did it.
    /// </summary>
    public record AdminAcceptMerchantOrderCommand : IRequest<Result<bool>>
    {
        public int OrderId { get; set; }
        public int MerchantId { get; set; }
        /// <inheritdoc cref="AcceptMerchantOrderCommand.ConfirmedVehicleIds"/>
        public List<int>? ConfirmedVehicleIds { get; set; }
    }

    public class AcceptMerchantOrderCommandHandler
        : IRequestHandler<AcceptMerchantOrderCommand, Result<bool>>,
          IRequestHandler<AdminAcceptMerchantOrderCommand, Result<bool>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IOrderRealtimeNotifier _realtime;

        public AcceptMerchantOrderCommandHandler(
            DatabaseContext context,
            IUserSession userSession,
            IOrderRealtimeNotifier realtime)
        {
            _context = context;
            _userSession = userSession;
            _realtime = realtime;
        }

        public async Task<Result<bool>> Handle(AcceptMerchantOrderCommand request, CancellationToken cancellationToken)
        {
            var merchant = await _context.Merchants
                .AsNoTracking()
                .OfUser(_context, _userSession.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            if (merchant == null)
                return Result.Failure<bool>("Merchant profile not found for current user");

            return await AcceptAsync(merchant, request.OrderId, request.ConfirmedVehicleIds, byAdmin: false, cancellationToken);
        }

        public async Task<Result<bool>> Handle(AdminAcceptMerchantOrderCommand request, CancellationToken cancellationToken)
        {
            var merchant = await _context.Merchants
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.MerchantId == request.MerchantId && !m.IsDeleted, cancellationToken);

            if (merchant == null)
                return Result.Failure<bool>($"Merchant with ID {request.MerchantId} not found");

            return await AcceptAsync(merchant, request.OrderId, request.ConfirmedVehicleIds, byAdmin: true, cancellationToken);
        }

        private async Task<Result<bool>> AcceptAsync(
            Domain.Models.Merchant merchant,
            int orderId,
            List<int>? confirmedVehicleIds,
            bool byAdmin,
            CancellationToken cancellationToken)
        {
            var order = await _context.Orders
                .AsTracking()
                .Include(o => o.OrderVehicles)
                    .ThenInclude(ov => ov.Vehicle)
                .FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);

            if (order == null)
                return Result.Failure<bool>($"Order with ID {orderId} not found");

            if (order.OrderState != OrderState.MerchantPending)
                return Result.Failure<bool>($"Cannot accept merchant invitation in {order.OrderState} state");

            var merchantOrders = await _context.MerchantOrders
                .AsTracking()
                .Where(mo => mo.OrderId == orderId)
                .ToListAsync(cancellationToken);

            var invitation = merchantOrders.FirstOrDefault(mo => mo.MerchantId == merchant.MerchantId);
            if (invitation == null)
                return Result.Failure<bool>("No invitation found for this merchant on the order");

            if (invitation.ResponseStatus == MerchantOrderResponseStatus.Rejected)
                return Result.Failure<bool>("Cannot accept a rejected merchant order invitation");

            var merchantVehicles = order.OrderVehicles
                .Where(ov => ov.Vehicle.MerchantId == merchant.MerchantId)
                .ToList();

            if (merchantVehicles.Count == 0)
                return Result.Failure<bool>("No vehicles on this order belong to the current merchant");

            var pendingVehicles = merchantVehicles
                .Where(ov => ov.MerchantResponseStatus == MerchantVehicleResponseStatus.Pending)
                .ToList();

            if (pendingVehicles.Count == 0)
                return Result.Failure<bool>("There are no pending vehicles left to confirm");

            if (confirmedVehicleIds == null || confirmedVehicleIds.Count == 0)
                return Result.Failure<bool>("Select at least one vehicle to confirm");

            var confirmedIds = confirmedVehicleIds.Distinct().ToHashSet();
            var pendingIds = pendingVehicles.Select(v => v.VehicleId).ToHashSet();

            if (confirmedIds.Any(id => !pendingIds.Contains(id)))
                return Result.Failure<bool>("One or more confirmed vehicles are not pending for this merchant");

            var actor = _userSession.UserName ?? "System";
            // Kept on the vehicles and the invitation, so the order history shows the admin answered for the merchant.
            var modifiedBy = byAdmin ? $"{actor} (admin for {merchant.FullName})" : actor;

            foreach (var ov in pendingVehicles)
            {
                if (confirmedIds.Contains(ov.VehicleId))
                    ov.ConfirmByMerchant(modifiedBy);
                else
                    ov.DeclineByMerchant(modifiedBy);
            }

            OrderFleetFinancialHelper.SyncInvitation(invitation, merchantVehicles, modifiedBy);

            if (OrderFleetFinancialHelper.CanMarkMerchantConfirmed(order, merchantOrders))
            {
                try
                {
                    order.MarkMerchantConfirmed(modifiedBy);
                }
                catch (InvalidOperationException ex)
                {
                    return Result.Failure<bool>(ex.Message);
                }
            }

            await _context.SaveChangesAsync(cancellationToken);

            var declinedCount = merchantVehicles.Count(v => v.MerchantResponseStatus == MerchantVehicleResponseStatus.Declined);
            var allConfirmed = OrderFleetFinancialHelper.CanMarkMerchantConfirmed(order, merchantOrders);
            var title = declinedCount > 0 ? "Merchant declined vehicles" : "Merchant confirmation";
            var titleAr = declinedCount > 0 ? "التاجر رفض مركبات" : "تأكيد التاجر";
            var message = declinedCount > 0
                ? $"Merchant {merchant.FullName} confirmed {confirmedIds.Count} vehicle(s) on order #{order.OrderCode} and declined {declinedCount}."
                : allConfirmed
                    ? $"Merchant {merchant.FullName} accepted order #{order.OrderCode}. All merchants confirmed."
                    : $"Merchant {merchant.FullName} accepted order #{order.OrderCode}. Waiting for other merchants.";
            var messageAr = declinedCount > 0
                ? $"التاجر {merchant.FullName} أكد {confirmedIds.Count} مركبة في الطلب #{order.OrderCode} ورفض {declinedCount}."
                : allConfirmed
                    ? $"التاجر {merchant.FullName} أكد الطلب #{order.OrderCode}. كل التجار أكدوا."
                    : $"التاجر {merchant.FullName} أكد الطلب #{order.OrderCode}. مستنيين باقي التجار.";

            if (byAdmin)
            {
                title += " (by admin)";
                titleAr += " (من الأدمن)";
                message = $"{actor} answered for the merchant. {message}";
                messageAr = $"{actor} رد بالنيابة عن التاجر. {messageAr}";
            }

            await _realtime.NotifyAsync(
                order.OrderId,
                title,
                message,
                NotificationType.OrderMerchantPending,
                cancellationToken: cancellationToken,
                titleAr: titleAr,
                messageAr: messageAr);

            return Result.Success(true);
        }
    }
}
