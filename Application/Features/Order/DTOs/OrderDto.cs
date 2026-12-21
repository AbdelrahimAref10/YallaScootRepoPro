using Domain.Enums;

namespace Application.Features.Order.DTOs
{
    public class OrderDto
    {
        public int OrderId { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int SubCategoryId { get; set; }
        public string SubCategoryName { get; set; } = string.Empty;
        public int CityId { get; set; }
        public string CityName { get; set; } = string.Empty;
        public int DestinationZoneId { get; set; }
        public DateTime ReservationDateFrom { get; set; }
        public DateTime ReservationDateTo { get; set; }
        public int VehiclesCount { get; set; }
        public decimal OrderSubTotal { get; set; }
        public decimal OrderTotal { get; set; }
        public decimal PreviousDebt { get; set; }
        public bool MoneyRefunded { get; set; }
        public string? Notes { get; set; }
        public string HotelName { get; set; } = string.Empty;
        public string HotelAddress { get; set; } = string.Empty;
        public string? HotelPhone { get; set; }
        public bool IsUrgent { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
        public OrderState OrderState { get; set; }
        public DateTime CreatedDate { get; set; }
        /// <summary>Card orders (create only): the SuperPay checkout page to open in a webview.</summary>
        public string? PaymentUrl { get; set; }
        /// <summary>Card orders (create only): the webview closes when it reaches an address starting with this.</summary>
        public string? PaymentReturnUrl { get; set; }
        /// <summary>
        /// Same as <see cref="PaymentUrl"/>, for customer app builds up to 7 (store versions before SuperPay), which
        /// open this field in their checkout webview. Remove once those builds are gone.
        /// </summary>
        public string? PayPalApproveLink { get; set; }

        /// <summary>Customer endpoints only: riders per vehicle trip, with the phone while that trip is under way.</summary>
        public List<CustomerOrderRiderDto>? Riders { get; set; }

        /// <summary>Customer endpoints only: the cost lines behind OrderTotal.</summary>
        public OrderPriceBreakdownDto? PriceBreakdown { get; set; }
    }
}

