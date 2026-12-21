namespace Application.Features.PaymentMethods.DTOs
{
    /// <summary>Customer app: one enabled payment method. <see cref="Method"/> is the value sent as PaymentMethodId.</summary>
    public class PaymentMethodOptionDto
    {
        /// <summary>PaymentMethod enum int: Cash=0, Card=1 (SuperPay).</summary>
        public int Method { get; set; }
        public string NameEn { get; set; } = string.Empty;
        public string NameAr { get; set; } = string.Empty;
    }

    /// <summary>Admin: a payment method with its names, switch and position.</summary>
    public class AdminPaymentMethodDto
    {
        /// <summary>PaymentMethod enum int: Cash=0, Card=1 (SuperPay).</summary>
        public int Method { get; set; }
        /// <summary>Enum name ("Cash", "Card"), fixed.</summary>
        public string Code { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string NameAr { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public int SortOrder { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
