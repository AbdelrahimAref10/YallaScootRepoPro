using Application.Features.PaymentMethods.DTOs;
using CSharpFunctionalExtensions;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.Query.GetAdminPaymentMethodsQuery
{
    /// <summary>Admin: every payment method, enabled or not, in display order.</summary>
    public record GetAdminPaymentMethodsQuery : IRequest<Result<List<AdminPaymentMethodDto>>>;

    public class GetAdminPaymentMethodsQueryHandler : IRequestHandler<GetAdminPaymentMethodsQuery, Result<List<AdminPaymentMethodDto>>>
    {
        private readonly DatabaseContext _context;

        public GetAdminPaymentMethodsQueryHandler(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result<List<AdminPaymentMethodDto>>> Handle(GetAdminPaymentMethodsQuery request, CancellationToken cancellationToken)
        {
            var rows = await _context.PaymentMethodSettings
                .OrderBy(p => p.SortOrder)
                .ThenBy(p => p.Method)
                .ToListAsync(cancellationToken);

            return Result.Success(rows.Select(ToDto).ToList());
        }

        internal static AdminPaymentMethodDto ToDto(Domain.Models.PaymentMethodSetting p) => new()
        {
            Method = (int)p.Method,
            Code = p.Method.ToString(),
            NameEn = p.NameEn,
            NameAr = p.NameAr,
            IsEnabled = p.IsEnabled,
            SortOrder = p.SortOrder,
            UpdatedAt = p.UpdatedAt,
            UpdatedBy = p.UpdatedBy
        };
    }
}
