using Application.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using Infrastructure.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Common
{
    /// <summary>
    /// Signs a customer in without a password (Google / Apple). The checks and the response are the
    /// customer branch of <see cref="Command.LoginCommand.LoginCommandHandler"/>: same messages for an
    /// inactive, blocked or deleted account, same token, refresh token and profile fields.
    /// </summary>
    public class CustomerSessionIssuer
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly IJwtSettings _jwtSettings;
        private readonly DatabaseContext _context;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly IImageService _imageService;

        public CustomerSessionIssuer(
            UserManager<ApplicationUser> userManager,
            IJwtTokenService jwtTokenService,
            IJwtSettings jwtSettings,
            DatabaseContext context,
            IDateTimeProvider dateTimeProvider,
            IImageService imageService)
        {
            _userManager = userManager;
            _jwtTokenService = jwtTokenService;
            _jwtSettings = jwtSettings;
            _context = context;
            _dateTimeProvider = dateTimeProvider;
            _imageService = imageService;
        }

        /// <summary>True when this user is a customer (role + a customer row that is not deleted).</summary>
        public async Task<bool> IsCustomerAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            if (!await _userManager.IsInRoleAsync(user, AppRoleNames.Customer))
                return false;

            return await _context.Customers.AnyAsync(c => c.UserId == user.Id && !c.IsDeleted, cancellationToken);
        }

        /// <summary>Everything the password login refuses (inactive, locked, not a customer, blocked, deleted).</summary>
        public async Task<Result> CheckCanSignInAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            if (!user.Active)
                return Result.Failure("User account is not active");

            // Deleted accounts are locked out for good (DeleteCustomerAccountCommand).
            if (await _userManager.IsLockedOutAsync(user))
                return Result.Failure("User account is not active");

            if (!await _userManager.IsInRoleAsync(user, AppRoleNames.Customer))
                return Result.Failure($"User is not authorized as {AppRoleNames.Customer}");

            var customer = await _context.Customers.AsTracking().FirstOrDefaultAsync(c => c.UserId == user.Id, cancellationToken);
            if (customer == null || customer.IsDeleted)
                return Result.Failure("Customer profile not found");
            if (customer.State == CustomerState.Blocked)
                return Result.Failure("Customer account is blocked. Please contact support.");
            // Same rule as the password login: registered before activation codes were switched off
            // and never entered one → activate now; a customer the admin deactivated stays out.
            if (!AccountActivation.CustomerRequiresCode
                && customer.State == CustomerState.InActive
                && !customer.IsInvitationCodeUsed)
            {
                customer.Activate("System");
                await _context.SaveChangesAsync(cancellationToken);
            }
            if (customer.State != CustomerState.Active)
                return Result.Failure("Not Verified");

            return Result.Success();
        }

        /// <summary>Checks the account, then fills <paramref name="response"/> exactly like the customer password login.</summary>
        public async Task<Result<T>> SignInAsync<T>(ApplicationUser user, T response, CancellationToken cancellationToken)
            where T : AuthResponse
        {
            var check = await CheckCanSignInAsync(user, cancellationToken);
            if (check.IsFailure)
                return Result.Failure<T>(check.Error);

            var roles = await _userManager.GetRolesAsync(user);
            var token = _jwtTokenService.GenerateToken(user, roles, null);
            var refreshToken = _jwtTokenService.GenerateRefreshToken();
            var refreshTokenExpires = _dateTimeProvider.Now.AddDays(_jwtSettings.RefreshTokenExpirationDays);

            _context.RefreshTokens.Add(RefreshToken.Create(
                user.Id,
                refreshToken,
                refreshTokenExpires,
                user.UserName ?? "System",
                _dateTimeProvider));

            await _context.SaveChangesAsync(cancellationToken);

            response.Token = token;
            response.RefreshToken = refreshToken;
            response.UserId = user.Id;
            response.UserName = user.UserName ?? string.Empty;
            response.Roles = roles.ToList();
            response.Role = (int)AppRole.Customer;

            var customer = await _context.Customers
                .Include(c => c.City)
                .FirstOrDefaultAsync(c => c.UserId == user.Id, cancellationToken);
            if (customer != null)
            {
                response.CustomerId = customer.CustomerId;
                response.PersonalImage = _imageService.GetImageUrl(customer.PersonalImage);
                response.CityId = customer.CityId;
                response.CityName = customer.City?.Name ?? string.Empty;
            }

            return Result.Success(response);
        }
    }
}
