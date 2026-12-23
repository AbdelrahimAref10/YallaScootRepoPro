namespace Infrastructure.Services
{
    /// <summary>Outcome of one email send. <see cref="Error"/> is a short reason when <see cref="Sent"/> is false.</summary>
    public sealed record EmailSendResult(bool Sent, string? Error = null)
    {
        public static EmailSendResult Ok() => new(true);
        public static EmailSendResult Fail(string error) => new(false, error);
    }

    public interface IEmailService
    {
        /// <summary>Email (Brevo) is switched on in the admin and the API key and sender address are filled in.</summary>
        Task<bool> IsAvailableAsync(CancellationToken cancellationToken = default);

        /// <summary>Sends one HTML email. Never throws: a failure comes back in the result.</summary>
        Task<EmailSendResult> SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken cancellationToken = default);

        /// <summary>Sends the code that confirms a new account.</summary>
        Task<EmailSendResult> SendActivationCodeAsync(string toEmail, string activationCode, CancellationToken cancellationToken = default);

        /// <summary>Sends the code for choosing a new password.</summary>
        Task<EmailSendResult> SendPasswordResetCodeAsync(string toEmail, string resetCode, CancellationToken cancellationToken = default);
    }
}
