using Application.Features.Customer.Common;
using Application.Features.Order.Common;
using Application.Features.Order.DTOs;
using Application.Features.Order.Services;
using Application.Features.PaymentMethods.Common;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Domain.Models;
using Domain.Services;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Order.Command.CreateOrderCommand
{
    public record CreateOrderCommand : IRequest<Result<OrderDto>>
    {
        public int SubCategoryId { get; set; }
        public int CityId { get; set; }
        public DateTime ReservationDateFrom { get; set; }
        public DateTime ReservationDateTo { get; set; }
        public List<int> VehicleIds { get; set; } = new();
        public string? Notes { get; set; }
        public string PassportImage { get; set; } = string.Empty;
        public string HotelName { get; set; } = string.Empty;
        public string HotelAddress { get; set; } = string.Empty;
        public string? HotelPhone { get; set; }
        public bool IsUrgent { get; set; }
        public int PaymentMethodId { get; set; }
        public decimal MobileTotal { get; set; }
        public int DestinationZoneId { get; set; }
    }

    public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, Result<OrderDto>>
    {
        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IPayPalService _payPalService;
        private readonly ICustomerNotifier _customerNotifier;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly IOrderRealtimeNotifier _realtime;

        public CreateOrderCommandHandler(
            DatabaseContext context,
            IUserSession userSession,
            IPayPalService payPalService,
            ICustomerNotifier customerNotifier,
            IDateTimeProvider dateTimeProvider,
            IOrderRealtimeNotifier realtime)
        {
            _context = context;
            _userSession = userSession;
            _payPalService = payPalService;
            _customerNotifier = customerNotifier;
            _dateTimeProvider = dateTimeProvider;
            _realtime = realtime;
        }

        public async Task<Result<OrderDto>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
        {
            var validator = new CreateOrderCommandValidator(_context, _dateTimeProvider);
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
            {
                return Result.Failure<OrderDto>(validationResult.Error);
            }

            if (_userSession.UserId <= 0)
            {
                return Result.Failure<OrderDto>("Customer not found or not authenticated");
            }

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.UserId == _userSession.UserId, cancellationToken);

            if (customer == null || customer.IsDeleted)
            {
                return Result.Failure<OrderDto>("Customer not found");
            }

            var customerId = customer.CustomerId;

            if (request.PaymentMethodId == (int)PaymentMethod.Cash && customer.CashBlock)
            {
                return Result.Failure<OrderDto>("Payment method not allowed. Cash payment is blocked for this customer.");
            }

            // Switched off by the admin (Payment methods page). Admin-created orders are not checked.
            var methodAvailable = await PaymentMethodAvailability.EnsureEnabledForCustomerAsync(_context, request.PaymentMethodId, cancellationToken);
            if (methodAvailable.IsFailure)
            {
                return Result.Failure<OrderDto>(methodAvailable.Error);
            }

            var subCategory = await _context.SubCategories
                .FirstOrDefaultAsync(sc => sc.SubCategoryId == request.SubCategoryId && sc.IsActive, cancellationToken);

            if (subCategory == null)
            {
                return Result.Failure<OrderDto>("SubCategory not found or inactive");
            }

            var city = await _context.Cities
                .Include(c => c.TieredDiscounts)
                .FirstOrDefaultAsync(c => c.CityId == request.CityId, cancellationToken);

            if (city == null)
            {
                return Result.Failure<OrderDto>("City not found");
            }

            var vehicleIds = request.VehicleIds.Distinct().ToList();

            var vehicles = await _context.Vehicles
                .AsTracking()
                .Include(v => v.Merchant)
                .Where(v => vehicleIds.Contains(v.VehicleId))
                .ToListAsync(cancellationToken);

            if (vehicles.Count != vehicleIds.Count)
            {
                return Result.Failure<OrderDto>("One or more vehicles not found");
            }

            if (!await OrderZoneFeeHelper.ZoneBelongsToCityAsync(_context, request.CityId, request.DestinationZoneId, cancellationToken))
            {
                return Result.Failure<OrderDto>("Destination zone is required and must belong to the order city group");
            }

            var from = request.ReservationDateFrom.Date;
            var to = request.ReservationDateTo.Date;

            var stillBookedOverlaps = await _context.ReservedVehiclesPerDays
                .AsNoTracking()
                .Include(rv => rv.Order)
                .Where(rv => vehicleIds.Contains(rv.VehicleId)
                    && rv.State == ReservedVehicleState.StillBooked
                    && rv.Order.OrderState != OrderState.Completed && rv.Order.OrderState != OrderState.Cancelled
                    && rv.DateFrom <= to
                    && rv.DateTo >= from)
                .Select(rv => new ValueTuple<int, DateTime, DateTime>(rv.VehicleId, rv.DateFrom, rv.DateTo))
                .ToListAsync(cancellationToken);

            var availability = Domain.Models.Order.EnsureSelectedVehiclesAreAvailable(
                vehicles,
                request.SubCategoryId,
                from,
                to,
                stillBookedOverlaps);

            if (availability.IsFailure)
            {
                return Result.Failure<OrderDto>(availability.Error);
            }

            var reservationDays = Domain.Models.Order.InclusiveReservationDays(from, to);

            var pendingCancellationFees = await CancellationDebtHelper.GetPendingCancellationFeesAsync(
                _context,
                customerId,
                cancellationToken);
            var previousDebt = CancellationDebtHelper.SumWithdraw(pendingCancellationFees);

            var rates = await OrderZoneFeeHelper.LoadRatesForCityAsync(_context, request.CityId, cancellationToken);
            var deliveryFees = OrderZoneFeeHelper.SumForVehicles(vehicles, request.DestinationZoneId, rates);
            var feesByVehicle = OrderZoneFeeHelper.FeesByVehicle(vehicles, request.DestinationZoneId, rates);

            var pricing = Domain.Models.Order.CalculatePricing(
                vehicles.Select(v => v.Price).ToList(),
                city,
                request.IsUrgent,
                reservationDays,
                deliveryFees,
                previousDebt);

            var mobileMatchesExpected = OrderCalculationService.ValidateTotalMatch(pricing.Total, request.MobileTotal, 0.50m);
            var mobileMatchesRentalOnly = previousDebt > 0
                && OrderCalculationService.ValidateTotalMatch(pricing.RentalTotal, request.MobileTotal, 0.50m);

            if (!mobileMatchesExpected && !mobileMatchesRentalOnly)
            {
                return Result.Failure<OrderDto>("There is a mistake in calculation");
            }

            var finalTotal = pricing.Total;

            var orderCode = GenerateOrderCode();
            var maxRetries = 10;
            var retryCount = 0;

            while (await _context.Orders.AnyAsync(o => o.OrderCode == orderCode, cancellationToken) && retryCount < maxRetries)
            {
                orderCode = GenerateOrderCode();
                retryCount++;
            }

            if (retryCount >= maxRetries)
            {
                return Result.Failure<OrderDto>("Failed to generate unique order code. Please try again.");
            }

            try
            {
                var actor = _userSession.UserName ?? "System";

                var order = Domain.Models.Order.Create(
                    customerId,
                    request.SubCategoryId,
                    request.CityId,
                    request.ReservationDateFrom,
                    request.ReservationDateTo,
                    request.DestinationZoneId,
                    pricing,
                    request.PassportImage,
                    request.HotelName,
                    request.HotelAddress,
                    request.PaymentMethodId,
                    request.IsUrgent,
                    orderCode,
                    request.HotelPhone,
                    request.Notes,
                    actor
                );

                await _context.Orders.AddAsync(order, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);

                CancellationDebtHelper.AttachPendingFeesToOrder(pendingCancellationFees, order.OrderId);

                var orderPayment = Domain.Models.OrderPayment.Create(
                    order.OrderId,
                    request.PaymentMethodId,
                    pricing.Total,
                    actor
                );

                await _context.OrderPayments.AddAsync(orderPayment, cancellationToken);

                // Vehicles assigned at create — order stays Pending (no auto-confirm)
                foreach (var vehicleId in vehicleIds)
                {
                    var fee = feesByVehicle.First(f => f.VehicleId == vehicleId).Fee;
                    var dailyPrice = vehicles.First(v => v.VehicleId == vehicleId).Price;
                    _context.OrderVehicles.Add(Domain.Models.OrderVehicle.Create(order.OrderId, vehicleId, dailyPrice, fee, actor));
                }

                var reservations = new List<Domain.Models.ReservedVehiclesPerDays>();
                var previousVehicleStatus = vehicles.ToDictionary(v => v.VehicleId, v => v.Status);

                foreach (var vehicle in vehicles)
                {
                    var currentDate = order.ReservationDateFrom.Date;
                    var endDate = order.ReservationDateTo.Date;

                    while (currentDate <= endDate)
                    {
                        var reservation = Domain.Models.ReservedVehiclesPerDays.Create(
                            vehicle.VehicleId,
                            order.SubCategoryId,
                            vehicle.VehicleCode,
                            order.OrderId,
                            currentDate,
                            currentDate,
                            actor
                        );
                        reservations.Add(reservation);
                        _context.ReservedVehiclesPerDays.Add(reservation);
                        currentDate = currentDate.AddDays(1);
                    }

                    vehicle.UpdateStatus(VehicleStatus.Rented, actor);
                }

                string? payPalApproveLink = null;
                string? payPalOrderId = null;

                if (request.PaymentMethodId == (int)PaymentMethod.PayPal)
                {
                    var createOrderResult = await _payPalService.CreatePayPalOrderAsync(order.OrderCode, finalTotal, "EUR");

                    if (createOrderResult.IsSuccess)
                    {
                        payPalApproveLink = createOrderResult.ApproveLink;
                        payPalOrderId = createOrderResult.PayPalOrderId;
                    }
                    else
                    {
                        // Nothing was charged. Keep the failed payment row for audit, but cancel the
                        // order and give back what it held (vehicle days, vehicle status, prior
                        // cancellation debt) so the customer can simply place the order again.
                        orderPayment.MarkAsFailed(actor);

                        foreach (var reservation in reservations)
                            reservation.Cancel(actor);

                        foreach (var vehicle in vehicles)
                            vehicle.UpdateStatus(previousVehicleStatus[vehicle.VehicleId], actor);

                        foreach (var wallet in pendingCancellationFees)
                            wallet.RevertToPending();

                        order.Cancel(actor);
                        // No money was collected, so there is nothing to refund (same as a cash cancel).
                        order.MarkMoneyRefunded(actor);

                        await _context.SaveChangesAsync(cancellationToken);
                        return Result.Failure<OrderDto>($"Failed to create PayPal order: {createOrderResult.ErrorMessage ?? "Unknown error"}");
                    }
                }

                await _context.SaveChangesAsync(cancellationToken);

                await SendOrderCreatedNotification(customer, order, cancellationToken);

                await _realtime.NotifyAsync(
                    order.OrderId,
                    "New Order Created",
                    $"New order #{order.OrderCode} has been created by customer {customer.FullName}",
                    NotificationType.OrderCreated,
                    notifyMerchants: false,
                    cancellationToken: cancellationToken,
                    titleAr: "طلب جديد",
                    messageAr: $"العميل {customer.FullName} عمل طلب جديد #{order.OrderCode}.");

                return Result.Success(new OrderDto
                {
                    OrderId = order.OrderId,
                    OrderCode = order.OrderCode,
                    CustomerId = order.CustomerId,
                    CustomerName = customer.FullName,
                    SubCategoryId = order.SubCategoryId,
                    SubCategoryName = subCategory.Name,
                    CityId = order.CityId,
                    CityName = city.Name,
                    DestinationZoneId = order.DestinationZoneId,
                    ReservationDateFrom = order.ReservationDateFrom,
                    ReservationDateTo = order.ReservationDateTo,
                    VehiclesCount = order.VehiclesCount,
                    OrderSubTotal = order.OrderSubTotal,
                    OrderTotal = order.OrderTotal,
                    PreviousDebt = order.PreviousDebt,
                    MoneyRefunded = order.MoneyRefunded,
                    Notes = order.Notes,
                    HotelName = order.HotelName,
                    HotelAddress = order.HotelAddress,
                    HotelPhone = order.HotelPhone,
                    IsUrgent = order.IsUrgent,
                    PaymentMethod = (PaymentMethod)order.PaymentMethodId,
                    OrderState = order.OrderState,
                    CreatedDate = order.CreatedDate,
                    PayPalApproveLink = payPalApproveLink,
                    PayPalOrderId = payPalOrderId
                });
            }
            catch (Exception ex)
            {
                return Result.Failure<OrderDto>($"Error creating order: {ex.Message}");
            }
        }

        private string GenerateOrderCode()
        {
            var datePart = _dateTimeProvider.Now.ToString("yyyyMMdd");
            var randomPart = GenerateRandomAlphanumeric(6);
            return $"ORD-{datePart}-{randomPart}";
        }

        private string GenerateRandomAlphanumeric(int length)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var random = new Random();
            return new string(Enumerable.Repeat(chars, length)
                .Select(s => s[random.Next(s.Length)]).ToArray());
        }

        private Task SendOrderCreatedNotification(Domain.Models.Customer customer, Domain.Models.Order order, CancellationToken cancellationToken)
        {
            return _customerNotifier.NotifyOrderAsync(
                order.OrderId,
                new CustomerPushText(
                    "تم استلام طلبك", "طلبك #{code} وصلنا، وهنبلغك بكل خطوة فيه.",
                    "Order placed", "We got your order #{code}. We will keep you posted on every step."),
                NotificationType.OrderCreated,
                cancellationToken);
        }
    }
}
