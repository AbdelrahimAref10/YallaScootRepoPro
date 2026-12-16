using Domain.Enums;

namespace Domain.Models
{
    /// <summary>
    /// Admin-controlled name and availability of one <see cref="PaymentMethod"/> (one row per method).
    /// The customer app lists only enabled methods, in <see cref="SortOrder"/>.
    /// </summary>
    public class PaymentMethodSetting
    {
        public int PaymentMethodSettingId { get; private set; }
        public PaymentMethod Method { get; private set; }
        public string NameEn { get; private set; } = string.Empty;
        public string NameAr { get; private set; } = string.Empty;
        public bool IsEnabled { get; private set; } = true;
        public int SortOrder { get; private set; }
        public DateTime UpdatedAt { get; private set; }
        public string? UpdatedBy { get; private set; }

        private PaymentMethodSetting() { }

        public static PaymentMethodSetting Create(PaymentMethod method, string nameEn, string nameAr, bool isEnabled, int sortOrder, DateTime now, string? updatedBy = null)
        {
            var setting = new PaymentMethodSetting { Method = method };
            setting.Update(nameEn, nameAr, isEnabled, sortOrder, now, updatedBy);
            return setting;
        }

        public void Update(string nameEn, string nameAr, bool isEnabled, int sortOrder, DateTime now, string? updatedBy = null)
        {
            if (string.IsNullOrWhiteSpace(nameEn))
                throw new ArgumentException("English name is required", nameof(nameEn));
            if (string.IsNullOrWhiteSpace(nameAr))
                throw new ArgumentException("Arabic name is required", nameof(nameAr));

            NameEn = nameEn.Trim();
            NameAr = nameAr.Trim();
            IsEnabled = isEnabled;
            SortOrder = sortOrder;
            UpdatedAt = now;
            UpdatedBy = updatedBy;
        }
    }
}
