using Application.Features.Auth.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ResetPasswordCommand
{
    public record ResetPasswordCommand : IRequest<Result<MessageResponse>>
    {
        public string? MobileNumber { get; set; }
        public string ResetCode { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result<MessageResponse>>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ResetPasswordCommandValidator _validator;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly OneTimeCodeLimiter _limiter;

        public ResetPasswordCommandHandler(
            UserManager<ApplicationUser> userManager,
            ResetPasswordCommandValidator validator,
            IDateTimeProvider dateTimeProvider,
            OneTimeCodeLimiter limiter)
        {
            _userManager = userManager;
            _validator = validator;
            _dateTimeProvider = dateTimeProvider;
            _limiter = limiter;
        }

        public async Task<Result<MessageResponse>> Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
        {
            request.MobileNumber = Application.Common.MobileNumberPolicy.Normalize(request.MobileNumber);

            var validationResult = await _validator.ValidateAsync(request, cancellationToken);
            if (validationResult.IsFailure)
                return Result.Failure<MessageResponse>(validationResult.Error);

            var user = await FindUserAsync(request, cancellationToken);
            if (user == null)
                return Result.Failure<MessageResponse>("User not found");

            if (!_limiter.TryGuess(CodePurpose.PasswordReset, request.MobileNumber))
                return Result.Failure<MessageResponse>(OneTimeCodeLimiter.TooManyGuesses);

            if (!user.ValidatePasswordResetCode(request.ResetCode, _dateTimeProvider))
                return Result.Failure<MessageResponse>("Invalid or expired reset code. Please request a new code.");

            // Validates first and writes the new hash in one update, so a rejected password
            // leaves the old one in place instead of locking the user out.
            var replaceResult = await Application.Common.PasswordPolicy.ReplacePasswordAsync(_userManager, user, request.NewPassword);
            if (replaceResult.IsFailure)
                return Result.Failure<MessageResponse>($"Failed to reset password: {replaceResult.Error}");

            user.ClearPasswordResetCode(_dateTimeProvider);
            await _userManager.UpdateAsync(user);

            return Result.Success(new MessageResponse
            {
                Message = "Password has been reset successfully. You can now login with your new password."
            });
        }

        private async Task<ApplicationUser?> FindUserAsync(ResetPasswordCommand request, CancellationToken cancellationToken)
            => await _userManager.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == request.MobileNumber, cancellationToken);
    }
}
