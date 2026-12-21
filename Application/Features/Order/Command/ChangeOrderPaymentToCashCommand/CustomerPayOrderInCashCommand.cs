using Application.Features.Order.Services;
using Application.Features.PaymentMethods.Common;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Order.Command.ChangeOrderPaymentToCashCommand
{
    /// <summary>
    /// Customer: a card order of theirs whose payment did not go through (Pending or Failed) is paid in cash on
    /// delivery instead. Same rule as the admin's switch (Order.ChangePaymentToCash), plus the customer's own
    /// cash rules: not cash-blocked, and cash still offered in the app.
    /// </summary>
    public record CustomerPayOrderInCashCommand(int OrderId) : IRequest<Result<bool>>;

    public class CustomerPayOrderInCashCommandHandler : IRequestHandler<CustomerPayOrderInCashCommand, Result<bool>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IOrderRealtimeNotifier _realtime;

        public CustomerPayOrderInCashCommandHandler(DatabaseContext context, IUserSession userSession, IOrderRealtimeNotifier realtime)
        {
            _context = context;
            _userSession = userSession;
            _realtime = realtime;
        }

        public async Task<Result<bool>> Handle(CustomerPayOrderInCashCommand request, CancellationToken cancellationToken)
        {
            if (_userSession.UserId <= 0)
                return Result.Failure<bool>("Customer not found");

            var customer = await _context.Customers
                .Where(c => c.UserId == _userSession.UserId)
                .Select(c => new { c.CustomerId, c.CashBlock, c.IsDeleted })
                .FirstOrDefaultAsync(cancellationToken);
            if (customer == null || customer.IsDeleted)
                return Result.Failure<bool>("Customer not found");

            if (customer.CashBlock)
                return Result.Failure<bool>("Payment method not allowed. Cash payment is blocked for this customer.");

            var cashAvailable = await PaymentMethodAvailability.EnsureEnabledForCustomerAsync(_context, (int)PaymentMethod.Cash, cancellationToken);
            if (cashAvailable.IsFailure)
                return Result.Failure<bool>(cashAvailable.Error);

            var order = await _context.Orders
                .AsTracking()
                .Include(o => o.OrderPayments)
                .Include(o => o.OrderVehicles)
                .FirstOrDefaultAsync(o => o.OrderId == request.OrderId && o.CustomerId == customer.CustomerId, cancellationToken);
            if (order == null)
                return Result.Failure<bool>($"Order with ID {request.OrderId} not found");

            try
            {
                order.ChangePaymentToCash(_userSession.UserName ?? "Customer");
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<bool>(ex.Message);
            }

            await _context.SaveChangesAsync(cancellationToken);

            await _realtime.NotifyAsync(
                order.OrderId,
                "Payment changed to cash",
                $"Order #{order.OrderCode} will be paid in cash on delivery.",
                NotificationType.OrderUpdated,
                cancellationToken: cancellationToken,
                titleAr: "تم تغيير الدفع إلى نقدي",
                messageAr: $"سيتم دفع الطلب #{order.OrderCode} نقدًا عند الاستلام.");

            return Result.Success(true);
        }
    }
}
