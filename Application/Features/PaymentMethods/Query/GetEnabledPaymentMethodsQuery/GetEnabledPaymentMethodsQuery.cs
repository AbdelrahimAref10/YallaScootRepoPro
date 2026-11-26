using Application.Features.PaymentMethods.DTOs;
using CSharpFunctionalExtensions;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PaymentMethods.Query.GetEnabledPaymentMethodsQuery
{
    /// <summary>Customer app: the methods the admin has switched on, in the order the admin set.</summary>
    public record GetEnabledPaymentMethodsQuery : IRequest<Result<List<PaymentMethodOptionDto>>>;

    public class GetEnabledPaymentMethodsQueryHandler : IRequestHandler<GetEnabledPaymentMethodsQuery, Result<List<PaymentMethodOptionDto>>>
    {
        private readonly DatabaseContext _context;

        public GetEnabledPaymentMethodsQueryHandler(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result<List<PaymentMethodOptionDto>>> Handle(GetEnabledPaymentMethodsQuery request, CancellationToken cancellationToken)
        {
            var items = await _context.PaymentMethodSettings
                .Where(p => p.IsEnabled)
                .OrderBy(p => p.SortOrder)
                .ThenBy(p => p.Method)
                .Select(p => new PaymentMethodOptionDto
                {
                    Method = (int)p.Method,
                    NameEn = p.NameEn,
                    NameAr = p.NameAr
                })
                .ToListAsync(cancellationToken);

            return Result.Success(items);
        }
    }
}
