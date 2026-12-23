using Application.Common;
using Application.Features.Auth.Common;
using Application.Features.Auth.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Enums;
using Infrastructure;
using Infrastructure.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Auth.Command.ResendActivationCodeCommand
{
    public record ResendActivationCodeCommand : IRequest<Result<CodeSentResponse>>
    {
        public int Role { get; set; }
        public string MobileNumber { get; set; } = string.Empty;
        public string? Email { get; set; }
        /// <summary>Customer only. VerificationBy int: 0 = SMS (default), 1 = the email on the account.</summary>
        public int? SendBy { get; set; }
    }

    public class ResendActivationCodeCommandHandler : IRequestHandler<ResendActivationCodeCommand, Result<CodeSentResponse>>
    {
        private readonly DatabaseContext _context;
        private readonly IInvitationCodeService _invitationCodeService;
        private readonly IDateTimeProvider _dateTimeProvider;
        private readonly OneTimeCodeSender _codeSender;

        public ResendActivationCodeCommandHandler(
            DatabaseContext context,
            IInvitationCodeService invitationCodeService,
            IDateTimeProvider dateTimeProvider,
            OneTimeCodeSender codeSender)
        {
            _context = context;
            _invitationCodeService = invitationCodeService;
            _dateTimeProvider = dateTimeProvider;
            _codeSender = codeSender;
        }

        public async Task<Result<CodeSentResponse>> Handle(ResendActivationCodeCommand request, CancellationToken cancellationToken)
        {
            if (!AppRoleNames.TryFromInt(request.Role, out var appRole))
                return Result.Failure<CodeSentResponse>("Invalid role");

            if (string.IsNullOrWhiteSpace(request.MobileNumber))
                return Result.Failure<CodeSentResponse>("Mobile number is required");

            request.MobileNumber = Application.Common.MobileNumberPolicy.Normalize(request.MobileNumber);

            var code = _invitationCodeService.GenerateInvitationCode();
            int verificationBy = string.IsNullOrWhiteSpace(request.Email)
                ? (int)VerificationBy.Phone
                : (int)VerificationBy.Email;
            string? email = request.Email;

            switch (appRole)
            {
                case AppRole.Customer:
                {
                    var customer = await _context.Customers.AsTracking()
                        .FirstOrDefaultAsync(c => c.MobileNumber == request.MobileNumber, cancellationToken);
                    if (customer == null)
                        return Result.Failure<CodeSentResponse>("Customer not found");

                    if (customer.State == CustomerState.Active)
                        return Result.Failure<CodeSentResponse>("Account is already active");

                    // Deactivated by the admin: the code was already used, a new one would never work.
                    if (customer.State != CustomerState.InActive || customer.IsInvitationCodeUsed)
                        return Result.Failure<CodeSentResponse>(AccountActivation.SignInError(customer));

                    // Same code while it is valid, so the SMS and the email show the same number.
                    if (customer.HasUsableInvitationCode(_dateTimeProvider))
                        code = customer.InvitationCode!;
                    customer.RegenerateInvitationCode(code, _dateTimeProvider);

                    var customerSave = await _context.SaveChangesAsyncWithResult(cancellationToken);
                    if (!customerSave.IsSuccess)
                        return Result.Failure<CodeSentResponse>($"Failed to resend code: {customerSave.ErrorMessage}");

                    return await _codeSender.SendAsync(
                        CodePurpose.Activation, customer.MobileNumber, customer.Email, code, request.SendBy, cancellationToken);
                }
                case AppRole.Merchant:
                {
                    var merchant = await _context.Merchants.AsTracking()
                        .FirstOrDefaultAsync(m => m.MobileNumber == request.MobileNumber, cancellationToken);
                    if (merchant == null)
                        return Result.Failure<CodeSentResponse>("Merchant not found");

                    if (merchant.IsActive)
                        return Result.Failure<CodeSentResponse>("Account is already active");

                    merchant.RegenerateInvitationCode(code, _dateTimeProvider);
                    email = merchant.Email;
                    break;
                }
                case AppRole.Delivery:
                {
                    var delivery = await _context.Deliveries.AsTracking()
                        .FirstOrDefaultAsync(d => d.MobileNumber == request.MobileNumber, cancellationToken);
                    if (delivery == null)
                        return Result.Failure<CodeSentResponse>("Delivery not found");

                    if (delivery.IsActive)
                        return Result.Failure<CodeSentResponse>("Account is already active");

                    delivery.RegenerateInvitationCode(code, _dateTimeProvider);
                    email = delivery.Email;
                    break;
                }
                default:
                    return Result.Failure<CodeSentResponse>("Unsupported role");
            }

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<CodeSentResponse>($"Failed to resend code: {saveResult.ErrorMessage}");

            await _invitationCodeService.SendInvitationCodeAsync(
                request.MobileNumber,
                email,
                verificationBy,
                code);

            return Result.Success(new CodeSentResponse
            {
                Message = "Activation code has been resent successfully."
            });
        }
    }
}
