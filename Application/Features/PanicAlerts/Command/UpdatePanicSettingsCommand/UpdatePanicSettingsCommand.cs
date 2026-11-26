using Application.Features.PanicAlerts.DTOs;
using CSharpFunctionalExtensions;
using Domain.Common;
using Domain.Models;
using Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PanicAlerts.Command.UpdatePanicSettingsCommand
{
    /// <summary>Admin: sets the emergency phone number (empty clears it).</summary>
    public record UpdatePanicSettingsCommand : IRequest<Result<PanicSettingsDto>>
    {
        public string? EmergencyPhone { get; set; }
    }

    public class UpdatePanicSettingsCommandHandler : IRequestHandler<UpdatePanicSettingsCommand, Result<PanicSettingsDto>>
    {
        private const int MaxPhoneLength = 50;

        private readonly DatabaseContext _context;
        private readonly IUserSession _userSession;
        private readonly IDateTimeProvider _dateTimeProvider;

        public UpdatePanicSettingsCommandHandler(DatabaseContext context, IUserSession userSession, IDateTimeProvider dateTimeProvider)
        {
            _context = context;
            _userSession = userSession;
            _dateTimeProvider = dateTimeProvider;
        }

        public async Task<Result<PanicSettingsDto>> Handle(UpdatePanicSettingsCommand request, CancellationToken cancellationToken)
        {
            var phone = request.EmergencyPhone?.Trim() ?? string.Empty;
            if (phone.Length > MaxPhoneLength)
                return Result.Failure<PanicSettingsDto>($"Emergency phone must not exceed {MaxPhoneLength} characters");
            if (phone.Length > 0 && !phone.All(c => char.IsDigit(c) || c is '+' or ' ' or '-'))
                return Result.Failure<PanicSettingsDto>("Emergency phone may contain digits, spaces, '+' and '-' only");

            var actor = _userSession.UserName ?? "System";
            var setting = await _context.AppSettings
                .AsTracking()
                .FirstOrDefaultAsync(s => s.Key == AppSettingKeys.EmergencyPhone, cancellationToken);

            if (setting == null)
                _context.AppSettings.Add(AppSetting.Create(AppSettingKeys.EmergencyPhone, phone, _dateTimeProvider.Now, actor));
            else
                setting.SetValue(phone, _dateTimeProvider.Now, actor);

            var saveResult = await _context.SaveChangesAsyncWithResult(cancellationToken);
            if (!saveResult.IsSuccess)
                return Result.Failure<PanicSettingsDto>($"Failed to save emergency phone: {saveResult.ErrorMessage}");

            return Result.Success(new PanicSettingsDto { EmergencyPhone = phone });
        }
    }
}
