using Domain.Enums;
using Domain.Models;

namespace Application.Common
{
    /// <summary>
    /// Which customers must enter the code before signing in. A customer who registers from an app
    /// version with the code screen (RegisterCommand.ConfirmByCode) stays inactive until the code is
    /// entered; the app recognises them at sign-in by <see cref="NotVerified"/>.
    /// </summary>
    public static class AccountActivation
    {
        public const string NotVerified = "Not Verified";
        public const string Deactivated = "Account is not active. Please contact support.";

        /// <summary>Codes are asked for again from this day; no code could be delivered before it.</summary>
        private static readonly DateTime CodesSinceUtc = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Registered while no code could be delivered and never entered one: activate at sign-in.
        /// A customer the admin deactivated had already used the code, so stays out.
        /// </summary>
        public static bool ActivatesOnSignIn(Customer customer) =>
            customer.State == CustomerState.InActive
            && !customer.IsInvitationCodeUsed
            && customer.CreatedDate < CodesSinceUtc;

        public static string SignInError(Customer customer) =>
            customer.State == CustomerState.InActive && !customer.IsInvitationCodeUsed ? NotVerified : Deactivated;
    }
}
