using Application.Common;
using Application.Features.PanicAlerts.DTOs;
using CSharpFunctionalExtensions;
using Domain.Enums;
using Domain.Models;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PanicAlerts.Query.GetPanicAlertsQuery
{
    /// <summary>Admin: panic alerts, open ones first, newest first.</summary>
    public record GetPanicAlertsQuery : IRequest<Result<PagedResult<AdminPanicAlertDto>>>
    {
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        /// <summary>Optional filter: Open=0, Resolved=1.</summary>
        public PanicAlertStatus? Status { get; set; }
    }

    public class GetPanicAlertsQueryHandler : IRequestHandler<GetPanicAlertsQuery, Result<PagedResult<AdminPanicAlertDto>>>
    {
        private readonly DatabaseContext _context;

        public GetPanicAlertsQueryHandler(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result<PagedResult<AdminPanicAlertDto>>> Handle(GetPanicAlertsQuery request, CancellationToken cancellationToken)
        {
            var pageNumber = request.PageNumber < 1 ? 1 : request.PageNumber;
            var pageSize = request.PageSize is < 1 or > 100 ? 20 : request.PageSize;

            var query = _context.PanicAlerts.AsQueryable();
            if (request.Status.HasValue)
                query = query.Where(p => p.Status == request.Status.Value);

            var totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderBy(p => p.Status)
                .ThenByDescending(p => p.CreatedAt)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new AdminPanicAlertDto
                {
                    PanicAlertId = p.PanicAlertId,
                    CustomerId = p.CustomerId,
                    CustomerName = p.Customer.FullName,
                    CustomerPhone = p.Customer.MobileNumber,
                    OrderId = p.OrderId,
                    OrderCode = p.Order != null ? p.Order.OrderCode : null,
                    Latitude = p.Latitude,
                    Longitude = p.Longitude,
                    CreatedAt = p.CreatedAt,
                    Status = p.Status,
                    ResolvedAt = p.ResolvedAt,
                    ResolvedBy = p.ResolvedBy,
                    Note = p.Note
                })
                .ToListAsync(cancellationToken);

            foreach (var item in items)
                item.MapUrl = PanicAlert.BuildMapUrl(item.Latitude, item.Longitude);

            return Result.Success(new PagedResult<AdminPanicAlertDto>
            {
                Items = items,
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            });
        }
    }
}
