using Domain.Enums;

namespace Domain.Models
{
    /// <summary>A customer pressed the panic button in the app. Admins see it until someone resolves it.</summary>
    public class PanicAlert
    {
        public int PanicAlertId { get; private set; }
        public int CustomerId { get; private set; }
        public int? OrderId { get; private set; }
        public double? Latitude { get; private set; }
        public double? Longitude { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public PanicAlertStatus Status { get; private set; } = PanicAlertStatus.Open;
        public DateTime? ResolvedAt { get; private set; }
        public string? ResolvedBy { get; private set; }
        public string? Note { get; private set; }

        public Customer Customer { get; private set; } = null!;
        public Order? Order { get; private set; }

        private PanicAlert() { }

        public static PanicAlert Create(int customerId, int? orderId, double? latitude, double? longitude, DateTime now)
        {
            if (customerId <= 0)
                throw new ArgumentException("Customer ID must be greater than zero", nameof(customerId));
            if (latitude.HasValue != longitude.HasValue)
                throw new ArgumentException("Latitude and longitude must be sent together");
            if (latitude is < -90 or > 90)
                throw new ArgumentException("Latitude must be between -90 and 90", nameof(latitude));
            if (longitude is < -180 or > 180)
                throw new ArgumentException("Longitude must be between -180 and 180", nameof(longitude));

            return new PanicAlert
            {
                CustomerId = customerId,
                OrderId = orderId,
                Latitude = latitude,
                Longitude = longitude,
                CreatedAt = now,
                Status = PanicAlertStatus.Open
            };
        }

        /// <summary>Google Maps link for the reported location, or null when the app sent none.</summary>
        public string? MapUrl => BuildMapUrl(Latitude, Longitude);

        public static string? BuildMapUrl(double? latitude, double? longitude) =>
            latitude.HasValue && longitude.HasValue
                ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"https://maps.google.com/?q={latitude.Value},{longitude.Value}")
                : null;

        public bool Resolve(string? note, DateTime now, string? resolvedBy)
        {
            if (Status == PanicAlertStatus.Resolved)
                return false;

            Status = PanicAlertStatus.Resolved;
            ResolvedAt = now;
            ResolvedBy = resolvedBy;
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            return true;
        }
    }
}
