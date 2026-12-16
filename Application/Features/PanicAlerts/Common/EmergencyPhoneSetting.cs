using Domain.Models;
using Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.PanicAlerts.Common
{
    /// <summary>Reads the <see cref="AppSettingKeys.EmergencyPhone"/> row of VO_AppSetting.</summary>
    public static class EmergencyPhoneSetting
    {
        public static async Task<string> GetAsync(DatabaseContext context, CancellationToken cancellationToken)
        {
            var value = await context.AppSettings
                .Where(s => s.Key == AppSettingKeys.EmergencyPhone)
                .Select(s => s.Value)
                .FirstOrDefaultAsync(cancellationToken);

            return value ?? string.Empty;
        }
    }
}
