using Application.Features.PanicAlerts.Common;
using Application.Features.PanicAlerts.DTOs;
using CSharpFunctionalExtensions;
using Infrastructure;
using MediatR;

namespace Application.Features.PanicAlerts.Query.GetPanicSettingsQuery
{
    /// <summary>Customer app and admin: the emergency phone number.</summary>
    public record GetPanicSettingsQuery : IRequest<Result<PanicSettingsDto>>;

    public class GetPanicSettingsQueryHandler : IRequestHandler<GetPanicSettingsQuery, Result<PanicSettingsDto>>
    {
        private readonly DatabaseContext _context;

        public GetPanicSettingsQueryHandler(DatabaseContext context)
        {
            _context = context;
        }

        public async Task<Result<PanicSettingsDto>> Handle(GetPanicSettingsQuery request, CancellationToken cancellationToken)
        {
            return Result.Success(new PanicSettingsDto
            {
                EmergencyPhone = await EmergencyPhoneSetting.GetAsync(_context, cancellationToken)
            });
        }
    }
}
