using Domain.Enums;

namespace Application.Features.MerchantNotification.DTOs
{
    public class MerchantNotificationDto
    {
        public int MerchantNotificationId { get; set; }
        public int MerchantId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        /// <summary>Arabic copy; null on older notifications (show Title / Message then).</summary>
        public string? TitleAr { get; set; }
        public string? MessageAr { get; set; }
        public int? OrderId { get; set; }
        public string? OrderCode { get; set; }
        public NotificationType NotificationType { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
