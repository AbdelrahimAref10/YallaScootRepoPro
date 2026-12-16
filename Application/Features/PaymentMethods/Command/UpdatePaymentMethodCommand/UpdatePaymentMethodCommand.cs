using Application.Features.PaymentMethods.DTOs;
using Application.Features.PaymentMethods.Query.GetAdminPaymentMethodsQuery;
using CSharpFunctionalExtensions;
using Domain.Common;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.Command.UpdatePaymentMethodCommand
{
    /// <summary>Admin: rename, switch on/off or move one payment method. The last enabled method cannot be switched off.</summary>
    public record UpdatePaymentMethodCommand : IRequest<Result<AdminPaymentMethodDto>>
    {
        /// <summary>PaymentMethod enum int (taken from the route).</summary>
        public int Method { get; set; }
        public string NameEn { get; set; } = string.Empty;
        public string NameAr { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public int SortOrder { get; set; }
    }

    public class UpdatePaymentMethodCommandHandler : IRequestHandler<UpdatePaymentMethodCommand, Result<AdminPaymentMethodDto>>
    {
        private const int MaxNameLength = 200;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;

        public UpdatePaymentMethodCommandHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<AdminPaymentMethodDto>> Handle(UpdatePaymentMethodCommand request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.NameEn))
                return Result.Failure<AdminPaymentMethodDto>("English name is required");
            if (string.IsNullOrWhiteSpace(request.NameAr))
                return Result.Failure<AdminPaymentMethodDto>("Arabic name is required");
            if (request.NameEn.Trim().Length > MaxNameLength || request.NameAr.Trim().Length > MaxNameLength)
                return Result.Failure<AdminPaymentMethodDto>($"Names must not exceed {MaxNameLength} characters");
            if (request.SortOrder < 0)
                return Result.Failure<AdminPaymentMethodDto>("Order must be zero or more");

            var setting = await _context.PaymentMethodSettings
                .AsTracking()
                .FirstOrDefaultAsync(p => (int)p.Method == request.Method, cancellationToken);
            if (setting == null)
                return Result.Failure<AdminPaymentMethodDto>("Payment method not found");

            if (setting.IsEnabled && !request.IsEnabled)
            {
                var othersEnabled = await _context.PaymentMethodSettings
                    .AnyAsync(p => p.IsEnabled && p.PaymentMethodSettingId != setting.PaymentMethodSettingId, cancellationToken);
                if (!othersEnabled)
                    return Result.Failure<AdminPaymentMethodDto>("At least one payment method must stay enabled");
            }

            setting.Update(request.NameEn, request.NameAr, request.IsEnabled, request.SortOrder, _dateTimeProvider.Now, _userSession.UserName ?? "System");

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<AdminPaymentMethodDto>($"Failed to save payment method: {saveResult.ErrorMessage}");

            return Result.Success(GetAdminPaymentMethodsQueryHandler.ToDto(setting));
        }
    }
}
