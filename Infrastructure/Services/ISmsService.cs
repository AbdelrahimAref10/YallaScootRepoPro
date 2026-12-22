namespace Infrastructure.Services
{
    /// <summary>Outcome of one SMS send. <see cref="Error"/> is a short reason when <see cref="Sent"/> is false.</summary>
    public sealed record SmsSendResult(bool Sent, string? Error = null)
    {
        public static SmsSendResult Ok() => new(true);
        public static SmsSendResult Fail(string error) => new(false, error);
    }

    public interface ISmsService
    {
        /// <summary>SMS is switched on in the admin and the account id, API key and sender are filled in.</summary>
        Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

        /// <summary>Sends a free-text SMS. Never throws: a failure comes back in the result.</summary>
        Task<SmsSendResult> SendSmsAsync(string mobileNumber, string message, CancellationToken cancellationToken = default);

        /// <summary>Sends a one-time code (activation or password reset) through the provider's OTP template.</summary>
        Task<SmsSendResult> SendActivationCodeAsync(string mobileNumber, string activationCode, CancellationToken cancellationToken = default);
    }
}
