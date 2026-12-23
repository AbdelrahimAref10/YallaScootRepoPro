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

        // SuperPay card gateway, edited on the admin Payment methods page.
        /// <summary>Merchant code from the SuperPay merchant portal (e.g. the test one, Yalla_Scoot_TST).</summary>
        public const string SuperPayMerchantCode = "SuperPay.MerchantCode";
        /// <summary>API key from the portal's Developers tab.</summary>
        public const string SuperPayApiKey = "SuperPay.ApiKey";
        /// <summary>Secure Hash Key from the portal's Developers tab: signs each payment request (HMAC-SHA256).</summary>
        public const string SuperPaySecureHashKey = "SuperPay.SecureHashKey";
        /// <summary>SuperPay domain; empty means https://merchant.super-pay.com.</summary>
        public const string SuperPayBaseUrl = "SuperPay.BaseUrl";
        /// <summary>"THREE_DS" (default) or "AUTH_AND_CAP".</summary>
        public const string SuperPayPaymentMode = "SuperPay.PaymentMode";
        /// <summary>
        /// "true": accept a SuperPay callback whose signature we cannot verify, when its merchant code, currency and
        /// amount match the order. SuperPay has not documented how it signs callbacks; switch off once it does.
        /// </summary>
        public const string SuperPayTrustUnsignedCallbacks = "SuperPay.TrustUnsignedCallbacks";

        // SMS provider (SMS Misr, api.smsmisr.com/api/v2), edited on the admin SMS page.
        /// <summary>"true": send real SMS. Off (default): nothing is sent and password reset by SMS is unavailable.</summary>
        public const string SmsEnabled = "Sms.Enabled";
        /// <summary>SMS Misr account id, sent as the X-Client-Id header.</summary>
        public const string SmsClientId = "Sms.ClientId";
        /// <summary>SMS Misr API key, sent as the Bearer token. Never returned to the admin page.</summary>
        public const string SmsApiKey = "Sms.ApiKey";
        /// <summary>Approved sender name (up to 11 characters), e.g. YallaScoot.</summary>
        public const string SmsSender = "Sms.Sender";
        /// <summary>"true": use the SMS Misr sandbox (free, nothing is delivered).</summary>
        public const string SmsUseSandbox = "Sms.UseSandbox";
        /// <summary>SMS Misr OTP template code; default sys-ar.</summary>
        public const string SmsOtpTemplate = "Sms.OtpTemplate";
        /// <summary>Last send attempt: time | number | result. Shown on the admin page.</summary>
        public const string SmsLastResult = "Sms.LastResult";

        // Email provider (Brevo, api.brevo.com/v3), edited on the admin SMS page.
        /// <summary>"true": codes can be sent by email.</summary>
        public const string EmailEnabled = "Email.Enabled";
        /// <summary>Brevo API key (xkeysib-...). Never returned to the admin page.</summary>
        public const string EmailApiKey = "Email.ApiKey";
        /// <summary>Sender address, verified in Brevo, e.g. no-reply@yallascoot.com.</summary>
        public const string EmailSender = "Email.Sender";
        /// <summary>Sender name the customer sees; default YallaScoot.</summary>
        public const string EmailSenderName = "Email.SenderName";
        /// <summary>Last send attempt: time | address | result. Shown on the admin page.</summary>
        public const string EmailLastResult = "Email.LastResult";
    }
}
