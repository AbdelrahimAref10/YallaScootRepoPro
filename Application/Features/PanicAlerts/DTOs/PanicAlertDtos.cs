using Domain.Enums;

namespace Application.Features.PanicAlerts.DTOs
{
    public class PanicSettingsDto
    {
        /// <summary>Number the app offers to call. Empty when the admin has not set one.</summary>
        public string EmergencyPhone { get; set; } = string.Empty;
    }

    public class PanicAlertCreatedDto
    {
        public int Id { get; set; }
        public string EmergencyPhone { get; set; } = string.Empty;
    }

    public class AdminPanicAlertDto
    {
        public int PanicAlertId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public int? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        /// <summary>https://maps.google.com/?q=lat,lng, or null when the app sent no location.</summary>
        public string? MapUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        /// <summary>Open=0, Resolved=1.</summary>
        public PanicAlertStatus Status { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public string? ResolvedBy { get; set; }
        public string? Note { get; set; }
    }
}
