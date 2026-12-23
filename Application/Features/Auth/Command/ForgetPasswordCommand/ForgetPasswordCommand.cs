using Application.Features.Auth.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ForgetPasswordCommand
{
    /// <summary>
    /// Sends a password reset code to the account with this mobile number: by SMS, or to the email
    /// saved on the account when <see cref="SendBy"/> is 1 or the SMS cannot go out.
    /// </summary>
    public record ForgetPasswordCommand : IRequest<Result<CodeSentResponse>>
    {
        public string? MobileNumber { get; set; }
        /// <summary>VerificationBy int: 0 = SMS (default), 1 = the email on the account.</summary>
        public int? SendBy { get; set; }
    }

    public class ForgetPasswordCommandHandler : IRequestHandler<ForgetPasswordCommand, Result<CodeSentResponse>>
    {
        private const int CodeMinutes = 15;

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IInvitationCodeService _invitationCodeService;
        private readonly OneTimeCodeSender _codeSender;
        private readonly ForgetPasswordCommandValidator _validator;
        private readonly IDateTimeProvider _dateTimeProvider;

        public ForgetPasswordCommandHandler(
            UserManager<ApplicationUser> userManager,
            IInvitationCodeService invitationCodeService,
            OneTimeCodeSender codeSender,
            ForgetPasswordCommandValidator validator,
            IDateTimeProvider dateTimeProvider)
        {
            _userManager = userManager;
            _invitationCodeService = invitationCodeService;
            _codeSender = codeSender;
            _validator = validator;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<CodeSentResponse>> Handle(ForgetPasswordCommand request, CancellationToken cancellationToken)
        {
            request.MobileNumber = Application.Common.MobileNumberPolicy.Normalize(request.MobileNumber);

            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
                return Result.Failure<CodeSentResponse>(validationResult.Error);

            var user = await _userManager.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.MobileNumber, cancellationToken);
            if (user == null)
                return Result.Failure<CodeSentResponse>("User not found");

            if (!user.Active)
                return Result.Failure<CodeSentResponse>("Account is not active");

            if (!await _codeSender.CanSendAsync(user.Email, cancellationToken))
                return Result.Failure<CodeSentResponse>("Password reset is not available right now. Please contact support.");

            // Same code while it is valid, so the SMS and the email show the same number.
            var code = !string.IsNullOrWhiteSpace(user.PasswordResetCode) && user.PasswordResetCodeExpiry > _dateTimeProvider.Now
                ? user.PasswordResetCode
                : _invitationCodeService.GenerateInvitationCode();
            user.SetPasswordResetCode(code, _dateTimeProvider, CodeMinutes);
            await _userManager.UpdateAsync(user);

            return await _codeSender.SendAsync(
                CodePurpose.PasswordReset, user.PhoneNumber ?? request.MobileNumber!, user.Email, code, request.SendBy, cancellationToken);
        }
    }
}
