namespace Domain.Models
{
    /// <summary>Simple key/value system setting, edited from the admin panel. Keys are in <see cref="AppSettingKeys"/>.</summary>
    public class AppSetting
    {
        public string Key { get; private set; } = string.Empty;
        public string Value { get; private set; } = string.Empty;
        public DateTime UpdatedAt { get; private set; }
        public string? UpdatedBy { get; private set; }

        private AppSetting() { }

        public static AppSetting Create(string key, string? value, DateTime now, string? updatedBy = null)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("Key is required", nameof(key));

            var setting = new AppSetting { Key = key.Trim() };
            setting.SetValue(value, now, updatedBy);
            return setting;
        }

        public void SetValue(string? value, DateTime now, string? updatedBy = null)
        {
            Value = value?.Trim() ?? string.Empty;
            UpdatedAt = now;
            UpdatedBy = updatedBy;
        }
    }

    public static class AppSettingKeys
    {
        /// <summary>Phone number the customer app offers to call from the panic button.</summary>
        public const string EmergencyPhone = "EmergencyPhone";
    }
}
