using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ForgetPasswordCommand
{
    /// <summary>Sends a password reset code by SMS to the account's mobile number. Email is no longer used.</summary>
    public record ForgetPasswordCommand : IRequest<Result<MessageResponse>>
    {
        public string? MobileNumber { get; set; }
    }

    public class ForgetPasswordCommandHandler : IRequestHandler<ForgetPasswordCommand, Result<MessageResponse>>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IInvitationCodeService _invitationCodeService;
        private readonly ISmsService _smsService;
        private readonly ForgetPasswordCommandValidator _validator;
        private readonly IDateTimeProvider _dateTimeProvider;

        public ForgetPasswordCommandHandler(
            UserManager<ApplicationUser> userManager,
            IInvitationCodeService invitationCodeService,
            ISmsService smsService,
            ForgetPasswordCommandValidator validator,
            IDateTimeProvider dateTimeProvider)
        {
            _userManager = userManager;
            _invitationCodeService = invitationCodeService;
            _smsService = smsService;
            _validator = validator;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<MessageResponse>> Handle(ForgetPasswordCommand request, CancellationToken cancellationToken)
        {
            request.MobileNumber = Application.Common.MobileNumberPolicy.Normalize(request.MobileNumber);

            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
                return Result.Failure<MessageResponse>(validationResult.Error);

            if (!await _smsService.IsAvailableAsync(cancellationToken))
                return Result.Failure<MessageResponse>("Password reset by SMS is not available right now. Please contact support.");

            var user = await _userManager.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.MobileNumber, cancellationToken);
            if (user == null)
                return Result.Failure<MessageResponse>("User not found");

            if (!user.Active)
                return Result.Failure<MessageResponse>("Account is not active");

            var code = _invitationCodeService.GenerateInvitationCode();
            user.SetPasswordResetCode(code, _dateTimeProvider, expiryMinutes: 15);
            await _userManager.UpdateAsync(user);

            var sent = await _smsService.SendActivationCodeAsync(user.PhoneNumber ?? request.MobileNumber!, code, cancellationToken);
            if (!sent.Sent)
                return Result.Failure<MessageResponse>("We could not send the SMS. Please try again in a few minutes.");

            return Result.Success(new MessageResponse
            {
                Message = "Password reset code has been sent to your phone."
            });
        }
    }
}
