using CSharpFunctionalExtensions;
using Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.Common
{
    public static class PaymentMethodAvailability
    {
        public const string DisabledMessage = "This payment method is not available right now. Please choose another one.";

        /// <summary>
        /// Customer paths only: fails when the admin switched this method off. A method without a
        /// settings row (none today) counts as enabled. Admin-created orders do not call this.
        /// </summary>
        public static async Task<Result> EnsureEnabledForCustomerAsync(DatabaseContext context, int paymentMethodId, CancellationToken cancellationToken)
        {
            var isEnabled = await context.PaymentMethodSettings
                .Where(p => (int)p.Method == paymentMethodId)
                .Select(p => (bool?)p.IsEnabled)
                .FirstOrDefaultAsync(cancellationToken);

            return isEnabled == false ? Result.Failure(DisabledMessage) : Result.Success();
        }
    }
}
