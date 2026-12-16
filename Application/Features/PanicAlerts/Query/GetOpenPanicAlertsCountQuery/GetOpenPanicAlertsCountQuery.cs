using CSharpFunctionalExtensions;
using Domain.Enums;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PanicAlerts.Query.GetOpenPanicAlertsCountQuery
{
    /// <summary>Admin menu badge: how many panic alerts are still open.</summary>
    public record GetOpenPanicAlertsCountQuery : IRequest<Result<int>>;

    public class GetOpenPanicAlertsCountQueryHandler : IRequestHandler<GetOpenPanicAlertsCountQuery, Result<int>>
    {
        private readonly DatabaseContext _context;

        public GetOpenPanicAlertsCountQueryHandler(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result<int>> Handle(GetOpenPanicAlertsCountQuery request, CancellationToken cancellationToken)
        {
            var count = await _context.PanicAlerts.CountAsync(p => p.Status == PanicAlertStatus.Open, cancellationToken);
            return Result.Success(count);
        }
    }
}
