using CSharpFunctionalExtensions;
using Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ExternalRegisterCommand
{
    /// <summary>The customer rules of RegisterCommandValidator, minus password, gender and register-as.</summary>
    public class ExternalRegisterCommandValidator
    {
        private readonly DatabaseContext _context;

        public ExternalRegisterCommandValidator(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result> ValidateAsync(ExternalRegisterCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.FullName))
                return Result.Failure("Full name is required");
            request.FullName = request.FullName.Trim();

            // Same rules as RegisterCommand: country code + number as digits, no "+".
            request.MobileNumber = Application.Common.MobileNumberPolicy.Normalize(request.MobileNumber);
            var mobileResult = Application.Common.MobileNumberPolicy.Validate(request.MobileNumber);
            if (mobileResult.IsFailure)
                return mobileResult;

            // Identity needs a unique email for every user; Apple's private relay address is fine.
            if (string.IsNullOrWhiteSpace(request.Email))
                return Result.Failure("Email is required");
            request.Email = request.Email.Trim();
            if (!IsValidEmail(request.Email))
                return Result.Failure("Invalid email format");

            if (!string.IsNullOrWhiteSpace(request.Gender) && request.Gender != "Male" && request.Gender != "Female")
                return Result.Failure("Gender must be either 'Male' or 'Female'");

            if (request.CityId <= 0)
                return Result.Failure("Valid city is required");

            if (request.ZoneId <= 0)
                return Result.Failure("Valid zone is required");

            var cityExists = await _context.Cities.AnyAsync(c => c.CityId == request.CityId && c.IsActive, cancellationToken);
            if (!cityExists)
                return Result.Failure("Invalid or inactive city");

            var zoneOk = await Application.Features.Order.Common.OrderZoneFeeHelper.ZoneBelongsToCityAsync(
                _context, request.CityId, request.ZoneId, cancellationToken);
            if (!zoneOk)
                return Result.Failure("Zone must belong to the selected city group");

            var existingCustomer = await _context.Customers
                .AnyAsync(c => c.MobileNumber == request.MobileNumber, cancellationToken);
            if (existingCustomer)
                return Result.Failure("Customer with this mobile number already exists");

            return Result.Success();
        }

        private static bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }
    }
}
