using CSharpFunctionalExtensions;
using Domain.Models;
using Infrastructure.Services;
using Microsoft.AspNetCore.Identity;

namespace Application.Features.Auth.Common
{
    public static class ExternalLoginLinker
    {
        /// <summary>
        /// When the provider verified an email that belongs to an existing customer, links the
        /// Google / Apple account to that customer (only after the account passes the sign-in checks)
        /// and returns the user. Returns null when there is no such account. Fails when the email
        /// belongs to a non-customer account (admin, merchant, rider), which is never linked.
        /// </summary>
        public static async Task<Result<ApplicationUser?>> TryLinkByEmailAsync(
            UserManager<ApplicationUser> userManager,
            CustomerSessionIssuer sessionIssuer,
            ExternalIdentity identity,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(identity.Email))
                return Result.Success<ApplicationUser?>(null);

            var user = await userManager.FindByEmailAsync(identity.Email);
            if (user == null)
                return Result.Success<ApplicationUser?>(null);

            if (!await sessionIssuer.IsCustomerAsync(user, cancellationToken))
                return Result.Failure<ApplicationUser?>("This email is used by another account. Please sign in with your mobile number and password.");

            var check = await sessionIssuer.CheckCanSignInAsync(user, cancellationToken);
            if (check.IsFailure)
                return Result.Failure<ApplicationUser?>(check.Error);

            var addResult = await userManager.AddLoginAsync(user, new UserLoginInfo(identity.Provider, identity.Subject, identity.Provider));
            if (!addResult.Succeeded)
            {
                var errors = string.Join(", ", addResult.Errors.Select(e => e.Description));
                return Result.Failure<ApplicationUser?>($"Failed to link {identity.Provider} account: {errors}");
            }

            return Result.Success<ApplicationUser?>(user);
        }
    }
}
