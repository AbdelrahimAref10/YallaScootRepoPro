using Application.Common;
using Application.Features.Auth.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Enums;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ExternalRegisterCommand
{
    /// <summary>
    /// Creates a customer for a Google / Apple account that external-login could not match
    /// (<c>requiresProfile: true</c>), without a password, and signs them in.
    /// </summary>
    public record ExternalRegisterCommand : IRequest<Result<ExternalLoginResponse>>
    {
        /// <summary>"Google" or "Apple".</summary>
        public string Provider { get; set; } = string.Empty;
        public string IdToken { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string MobileNumber { get; set; } = string.Empty;
        public int CityId { get; set; }
        public int ZoneId { get; set; }
        /// <summary>Used only when the token carries no verified email (Apple private relay is a valid email).</summary>
        public string? Email { get; set; }
        /// <summary>Optional "Male" / "Female"; stored as "Unspecified" when not sent.</summary>
        public string? Gender { get; set; }
    }

    public class ExternalRegisterCommandHandler : IRequestHandler<ExternalRegisterCommand, Result<ExternalLoginResponse>>
    {
        public const string UnspecifiedGender = "Unspecified";

        private readonly DatabaseContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IInvitationCodeService _invitationCodeService;
        private readonly IExternalTokenValidator _tokenValidator;
        private readonly CustomerSessionIssuer _sessionIssuer;
        private readonly ExternalRegisterCommandValidator _validator;

        public ExternalRegisterCommandHandler(
            DatabaseContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<ApplicationRole> roleManager,
            IInvitationCodeService invitationCodeService,
            IExternalTokenValidator tokenValidator,
            CustomerSessionIssuer sessionIssuer,
            ExternalRegisterCommandValidator validator)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _invitationCodeService = invitationCodeService;
            _tokenValidator = tokenValidator;
            _sessionIssuer = sessionIssuer;
            _validator = validator;
        }

        public async Task<Result<ExternalLoginResponse>> Handle(ExternalRegisterCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.IdToken))
                return Result.Failure<ExternalLoginResponse>("ID token is required");

            var tokenResult = await _tokenValidator.ValidateAsync(request.Provider, request.IdToken, cancellationToken);
            if (!tokenResult.IsValid || tokenResult.Identity == null)
                return Result.Failure<ExternalLoginResponse>(tokenResult.Error ?? "Invalid token");

            var identity = tokenResult.Identity;

            // Already registered (double tap, or the app retried): just sign in.
            var existing = await _userManager.FindByLoginAsync(identity.Provider, identity.Subject);
            if (existing != null)
                return await _sessionIssuer.SignInAsync(existing, new ExternalLoginResponse(), cancellationToken);

            // The verified email already belongs to a customer: link instead of creating a second account.
            var linked = await ExternalLoginLinker.TryLinkByEmailAsync(_userManager, _sessionIssuer, identity, cancellationToken);
            if (linked.IsFailure)
                return Result.Failure<ExternalLoginResponse>(linked.Error);
            if (linked.Value != null)
                return await _sessionIssuer.SignInAsync(linked.Value, new ExternalLoginResponse(), cancellationToken);

            // The token's email wins over the one typed in the app.
            if (!string.IsNullOrWhiteSpace(identity.Email))
                request.Email = identity.Email;

            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
                return Result.Failure<ExternalLoginResponse>(validationResult.Error);

            var roleName = AppRoleNames.Customer;
            if (!await _roleManager.RoleExistsAsync(roleName))
                return Result.Failure<ExternalLoginResponse>($"Role '{roleName}' is not configured");

            var existingByPhone = await _userManager.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.MobileNumber, cancellationToken);
            if (existingByPhone != null)
                return Result.Failure<ExternalLoginResponse>("User with this mobile number already exists");

            var existingByEmail = await _userManager.FindByEmailAsync(request.Email!);
            if (existingByEmail != null)
                return Result.Failure<ExternalLoginResponse>("User with this email already exists");

            var emailVerifiedByProvider = string.Equals(identity.Email, request.Email, StringComparison.OrdinalIgnoreCase);

            var user = new ApplicationUser
            {
                UserName = request.MobileNumber,
                Email = request.Email,
                PhoneNumber = request.MobileNumber,
                EmailConfirmed = emailVerifiedByProvider,
                PhoneNumberConfirmed = true,
                Active = true,
                CreatedBy = "System",
                CreatedDate = DateTime.UtcNow,
                LastModifiedDate = DateTime.UtcNow
            };

            // No password: this customer signs in with Google / Apple only.
            var createResult = await _userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                return Result.Failure<ExternalLoginResponse>($"Failed to create user: {errors}");
            }

            var roleResult = await _userManager.AddToRoleAsync(user, roleName);
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                return Result.Failure<ExternalLoginResponse>($"Failed to assign role: {errors}");
            }

            var loginResult = await _userManager.AddLoginAsync(user, new UserLoginInfo(identity.Provider, identity.Subject, identity.Provider));
            if (!loginResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                var errors = string.Join(", ", loginResult.Errors.Select(e => e.Description));
                return Result.Failure<ExternalLoginResponse>($"Failed to link {identity.Provider} account: {errors}");
            }

            var customer = Domain.Models.Customer.Create(
                user.Id,
                request.MobileNumber,
                request.FullName,
                string.IsNullOrWhiteSpace(request.Gender) ? UnspecifiedGender : request.Gender.Trim(),
                _invitationCodeService.GenerateInvitationCode(),
                request.CityId,
                request.ZoneId,
                (int)RegisterAs.Individual,
                (int)VerificationBy.Email,
                request.Email,
                null,
                null,
                "System");

            // Google / Apple already vouched for this person: active immediately, like every
            // customer registration since activation codes were switched off.
            customer.Activate("System");

            _context.Customers.Add(customer);
            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
            {
                await _userManager.DeleteAsync(user);
                return Result.Failure<ExternalLoginResponse>($"Failed to save customer: {saveResult.ErrorMessage}");
            }

            return await _sessionIssuer.SignInAsync(user, new ExternalLoginResponse(), cancellationToken);
        }
    }
}
