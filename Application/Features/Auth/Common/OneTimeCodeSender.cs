using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Enums;
using Infrastructure.Services;

namespace Application.Features.Auth.Common
{
    /// <summary>
    /// Sends a customer's one-time code. SMS first; email when the customer asks for it, or by itself
    /// when the SMS cannot go out (switched off, or refused, e.g. a country the provider does not cover).
    /// </summary>
    public class OneTimeCodeSender
    {
        public const string Sms = "sms";
        public const string Email = "email";

        private const string SendFailed = "We could not send the code. Please try again in a few minutes.";

        private readonly ISmsService _smsService;
        private readonly IEmailService _emailService;
        private readonly OneTimeCodeLimiter _limiter;

        public OneTimeCodeSender(ISmsService smsService, IEmailService emailService, OneTimeCodeLimiter limiter)
        {
            _smsService = smsService;
            _emailService = emailService;
            _limiter = limiter;
        }

        /// <summary>At least one channel can reach this customer.</summary>
        public async Task<bool> CanSendAsync(string? email, CancellationToken cancellationToken)
            => await _smsService.IsAvailableAsync(cancellationToken) || await CanSendByEmailAsync(email, cancellationToken);

        public async Task<bool> CanSendByEmailAsync(string? email, CancellationToken cancellationToken)
            => !string.IsNullOrWhiteSpace(email) && await _emailService.IsAvailableAsync(cancellationToken);

        /// <param name="sendBy">VerificationBy int: null or 0 = SMS first, 1 = email.</param>
        public async Task<Result<CodeSentResponse>> SendAsync(
            CodePurpose purpose, string mobileNumber, string? email, string code, int? sendBy, CancellationToken cancellationToken)
        {
            var canEmail = await CanSendByEmailAsync(email, cancellationToken);

            if (sendBy == (int)VerificationBy.Email)
            {
                return canEmail
                    ? await SendByEmailAsync(purpose, mobileNumber, email!, code, cancellationToken)
                    : Result.Failure<CodeSentResponse>("The code cannot be sent by email for this account.");
            }

            if (await _smsService.IsAvailableAsync(cancellationToken))
            {
                var refused = _limiter.TrySend(purpose, Sms, mobileNumber);
                if (refused != null)
                    return Result.Failure<CodeSentResponse>(refused);

                var sent = await _smsService.SendActivationCodeAsync(mobileNumber, code, cancellationToken);
                if (sent.Sent)
                    return Result.Success(Response(Sms, "The code has been sent to your phone.", canEmail, email));
            }

            return canEmail
                ? await SendByEmailAsync(purpose, mobileNumber, email!, code, cancellationToken)
                : Result.Failure<CodeSentResponse>(SendFailed);
        }

        private async Task<Result<CodeSentResponse>> SendByEmailAsync(
            CodePurpose purpose, string mobileNumber, string email, string code, CancellationToken cancellationToken)
        {
            var refused = _limiter.TrySend(purpose, Email, mobileNumber);
            if (refused != null)
                return Result.Failure<CodeSentResponse>(refused);

            var sent = purpose == CodePurpose.PasswordReset
                ? await _emailService.SendPasswordResetCodeAsync(email, code, cancellationToken)
                : await _emailService.SendActivationCodeAsync(email, code, cancellationToken);

            return sent.Sent
                ? Result.Success(Response(Email, "The code has been sent to your email.", true, email))
                : Result.Failure<CodeSentResponse>(SendFailed);
        }

        private static CodeSentResponse Response(string sentBy, string message, bool canEmail, string? email) => new()
        {
            SentBy = sentBy,
            Message = message,
            CanSendByEmail = canEmail,
            EmailHint = Hide(email)
        };

        /// <summary>mostafa@gmail.com → mo***@gmail.com.</summary>
        private static string? Hide(string? email)
        {
            var at = email?.IndexOf('@') ?? -1;
            return at <= 0 ? null : email![..Math.Min(2, at)] + "***" + email[at..];
        }
    }
}
