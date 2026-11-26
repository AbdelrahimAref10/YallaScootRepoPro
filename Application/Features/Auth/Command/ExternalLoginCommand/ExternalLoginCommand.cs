using Application.Features.Auth.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Models;
using Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;

namespace Application.Features.Auth.Command.ExternalLoginCommand
{
    /// <summary>Customer sign-in with a Google or Apple ID token.</summary>
    public record ExternalLoginCommand : IRequest<Result<ExternalLoginResponse>>
    {
        /// <summary>"Google" or "Apple".</summary>
        public string Provider { get; set; } = string.Empty;
        public string IdToken { get; set; } = string.Empty;
        /// <summary>Apple sends the name only on the first sign-in, so the app passes it on. Used only to prefill the profile.</summary>
        public string? FullName { get; set; }
        /// <summary>Same as <see cref="FullName"/>. Never used to match an account; only the token's email is.</summary>
        public string? Email { get; set; }
    }

    public class ExternalLoginCommandHandler : IRequestHandler<ExternalLoginCommand, Result<ExternalLoginResponse>>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IExternalTokenValidator _tokenValidator;
        private readonly CustomerSessionIssuer _sessionIssuer;

        public ExternalLoginCommandHandler(
            UserManager<ApplicationUser> userManager,
            IExternalTokenValidator tokenValidator,
            CustomerSessionIssuer sessionIssuer)
        {
            _userManager = userManager;
            _tokenValidator = tokenValidator;
            _sessionIssuer = sessionIssuer;
        }

        public async Task<Result<ExternalLoginResponse>> Handle(ExternalLoginCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.IdToken))
                return Result.Failure<ExternalLoginResponse>("ID token is required");

            var validation = await _tokenValidator.ValidateAsync(request.Provider, request.IdToken, cancellationToken);
            if (!validation.IsValid || validation.Identity == null)
                return Result.Failure<ExternalLoginResponse>(validation.Error ?? "Invalid token");

            var identity = validation.Identity;

            // 1. This Google / Apple account is already linked.
            var user = await _userManager.FindByLoginAsync(identity.Provider, identity.Subject);
            if (user != null)
                return await _sessionIssuer.SignInAsync(user, new ExternalLoginResponse(), cancellationToken);

            // 2. A customer with the email the provider verified: link it and sign in.
            var linked = await ExternalLoginLinker.TryLinkByEmailAsync(_userManager, _sessionIssuer, identity, cancellationToken);
            if (linked.IsFailure)
                return Result.Failure<ExternalLoginResponse>(linked.Error);
            if (linked.Value != null)
                return await _sessionIssuer.SignInAsync(linked.Value, new ExternalLoginResponse(), cancellationToken);

            // 3. New customer: the app completes the profile and calls external-register.
            return Result.Success(new ExternalLoginResponse
            {
                RequiresProfile = true,
                Email = identity.Email ?? Trimmed(request.Email),
                FullName = identity.FullName ?? Trimmed(request.FullName)
            });
        }

        private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
