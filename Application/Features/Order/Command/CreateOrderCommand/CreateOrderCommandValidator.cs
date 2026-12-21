using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.Order.Command.CreateOrderCommand
{
    public class CreateOrderCommandValidator
    {
        private readonly DatabaseContext _context;
        private readonly IDateTimeProvider _dateTimeProvider;

        public CreateOrderCommandValidator(DatabaseContext context, IDateTimeProvider dateTimeProvider)
        {
            _context = context;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result> ValidateAsync(CreateOrderCommand request, CancellationToken cancellationToken)
        {
            if (request.SubCategoryId <= 0)
                return Result.Failure("SubCategory ID is required");

            var subCategoryExists = await _context.SubCategories
                .AnyAsync(sc => sc.SubCategoryId == request.SubCategoryId && sc.IsActive, cancellationToken);
            if (!subCategoryExists)
                return Result.Failure("SubCategory not found or inactive");

            if (request.CityId <= 0)
                return Result.Failure("City ID is required");

            var cityExists = await _context.Cities
                .AnyAsync(c => c.CityId == request.CityId, cancellationToken);
            if (!cityExists)
                return Result.Failure("City not found");

            if (request.DestinationZoneId <= 0)
                return Result.Failure("Destination zone is required");

            if (request.ReservationDateFrom < _dateTimeProvider.Now.Date)
                return Result.Failure("Reservation date from must be a future date");

            if (request.ReservationDateTo < request.ReservationDateFrom)
                return Result.Failure("Reservation date to must be greater than or equal to reservation date from");

            if (request.VehicleIds == null || request.VehicleIds.Count == 0)
                return Result.Failure("At least one vehicle must be selected");

            if (request.VehicleIds.Distinct().Count() != request.VehicleIds.Count)
                return Result.Failure("Duplicate vehicle IDs are not allowed");

            if (string.IsNullOrWhiteSpace(request.PassportImage))
                return Result.Failure("Passport image is required");

            if (string.IsNullOrWhiteSpace(request.HotelAddress))
                return Result.Failure("Hotel address is required");

            if (request.HotelAddress.Length > 500)
                return Result.Failure("Hotel address must not exceed 500 characters");

            // Column limits in OrderConfiguration: longer text failed the insert
            // with "An error occurred while saving the entity changes".
            if (request.HotelName != null && request.HotelName.Trim().Length > 256)
                return Result.Failure("Hotel name must not exceed 256 characters");

            if (request.HotelPhone != null && request.HotelPhone.Trim().Length > 20)
                return Result.Failure("Hotel phone must not exceed 20 characters");

            if (request.Notes != null && request.Notes.Length > 1000)
                return Result.Failure("Notes must not exceed 1000 characters");

            if (!Enum.IsDefined(typeof(PaymentMethod), request.PaymentMethodId))
                return Result.Failure("Invalid payment method");

            if (request.MobileTotal < 0)
                return Result.Failure("Mobile total must be greater than or equal to zero");

            return Result.Success();
        }
    }
}
