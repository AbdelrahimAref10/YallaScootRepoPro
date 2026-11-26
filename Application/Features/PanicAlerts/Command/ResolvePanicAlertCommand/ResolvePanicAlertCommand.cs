using CSharpFunctionalExtensions;
using Domain.Common;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PanicAlerts.Command.ResolvePanicAlertCommand
{
    /// <summary>Admin: closes an open panic alert with an optional note.</summary>
    public record ResolvePanicAlertCommand : IRequest<Result<bool>>
    {
        /// <summary>Taken from the route.</summary>
        public int PanicAlertId { get; set; }
        public string? Note { get; set; }
    }

    public class ResolvePanicAlertCommandHandler : IRequestHandler<ResolvePanicAlertCommand, Result<bool>>
    {
        private const int MaxNoteLength = 1000;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;

        public ResolvePanicAlertCommandHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<bool>> Handle(ResolvePanicAlertCommand request, CancellationToken cancellationToken)
        {
            if (request.Note?.Trim().Length > MaxNoteLength)
                return Result.Failure<bool>($"Note must not exceed {MaxNoteLength} characters");

            var alert = await _context.PanicAlerts
                .AsTracking()
                .FirstOrDefaultAsync(p => p.PanicAlertId == request.PanicAlertId, cancellationToken);
            if (alert == null)
                return Result.Failure<bool>("Panic alert not found");

            if (!alert.Resolve(request.Note, _dateTimeProvider.Now, _userSession.UserName ?? "System"))
                return Result.Failure<bool>("This alert is already resolved");

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<bool>($"Failed to resolve panic alert: {saveResult.ErrorMessage}");

            return Result.Success(true);
        }
    }
}
