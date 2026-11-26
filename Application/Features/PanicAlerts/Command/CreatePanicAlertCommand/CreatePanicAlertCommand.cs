using Application.Features.PanicAlerts.Common;
using Application.Features.PanicAlerts.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace Application.Features.PanicAlerts.Command.CreatePanicAlertCommand
{
    /// <summary>
    /// Customer pressed the panic button. The alert is saved and every admin is notified (stored
    /// notification + live SignalR) with the customer name, phone, order and a Google Maps link.
    /// </summary>
    public record CreatePanicAlertCommand : IRequest<Result<PanicAlertCreatedDto>>
    {
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        /// <summary>Must be one of the customer's orders. When null, the customer's current open order is used, if any.</summary>
        public int? OrderId { get; set; }
    }

    public class CreatePanicAlertCommandHandler : IRequestHandler<CreatePanicAlertCommand, Result<PanicAlertCreatedDto>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly IAdminNotificationHubService _adminNotifications;

        public CreatePanicAlertCommandHandler(
            DatabaseContext context,
            IUserSession userSession,
            IDateTimeProvider dateTimeProvider,
            IAdminNotificationHubService adminNotifications)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
            _adminNotifications = adminNotifications;
        }

        public async Task<Result<PanicAlertCreatedDto>> Handle(CreatePanicAlertCommand request, CancellationToken cancellationToken)
        {
            if (_userSession.UserId <= 0)
                return Result.Failure<PanicAlertCreatedDto>("Customer not authenticated");

            if (request.Latitude.HasValue != request.Longitude.HasValue)
                return Result.Failure<PanicAlertCreatedDto>("Latitude and longitude must be sent together");
            if (request.Latitude is < -90 or > 90)
                return Result.Failure<PanicAlertCreatedDto>("Latitude must be between -90 and 90");
            if (request.Longitude is < -180 or > 180)
                return Result.Failure<PanicAlertCreatedDto>("Longitude must be between -180 and 180");

            // Blocked customers can still raise an alert: this is about safety, not ordering.
            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.UserId == _userSession.UserId, cancellationToken);
            if (customer == null || customer.IsDeleted)
                return Result.Failure<PanicAlertCreatedDto>("Customer not found");

            int? orderId;
            string? orderCode;
            if (request.OrderId is > 0)
            {
                var order = await _context.Orders
                    .Where(o => o.OrderId == request.OrderId.Value && o.CustomerId == customer.CustomerId)
                    .Select(o => new { o.OrderId, o.OrderCode })
                    .FirstOrDefaultAsync(cancellationToken);
                if (order == null)
                    return Result.Failure<PanicAlertCreatedDto>("Order not found");
                orderId = order.OrderId;
                orderCode = order.OrderCode;
            }
            else
            {
                // The open order furthest along (the customer has the vehicle > on the way > ...), newest first.
                var current = await _context.Orders
                    .Where(o => o.CustomerId == customer.CustomerId
                                && o.OrderState != OrderState.Completed
                                && o.OrderState != OrderState.Cancelled
                                && o.OrderState != OrderState.CustomerRejectedReceipt)
                    .OrderByDescending(o => o.OrderState)
                    .ThenByDescending(o => o.CreatedDate)
                    .Select(o => new { o.OrderId, o.OrderCode })
                    .FirstOrDefaultAsync(cancellationToken);
                orderId = current?.OrderId;
                orderCode = current?.OrderCode;
            }

            var alert = PanicAlert.Create(customer.CustomerId, orderId, request.Latitude, request.Longitude, _dateTimeProvider.Now);
            _context.PanicAlerts.Add(alert);

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<PanicAlertCreatedDto>($"Failed to save panic alert: {saveResult.ErrorMessage}");

            try
            {
                await _adminNotifications.SendNotificationAsync(
                    "Panic alert",
                    BuildMessage(alert, customer, orderCode),
                    NotificationType.PanicAlert,
                    orderId,
                    orderCode);
            }
            catch
            {
                // The alert is saved and listed on the Panic alerts page even if the live notify fails.
            }

            return Result.Success(new PanicAlertCreatedDto
            {
                Id = alert.PanicAlertId,
                EmergencyPhone = await EmergencyPhoneSetting.GetAsync(_context, cancellationToken)
            });
        }

        private static string BuildMessage(PanicAlert alert, Domain.Models.Customer customer, string? orderCode)
        {
            var parts = new List<string>
            {
                $"{customer.FullName} ({customer.MobileNumber}) pressed the panic button at {alert.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}."
            };
            if (!string.IsNullOrEmpty(orderCode))
                parts.Add($"Order #{orderCode}.");
            parts.Add(alert.MapUrl != null ? $"Location: {alert.MapUrl}" : "Location: not shared.");
            return string.Join(" ", parts);
        }
    }
}
