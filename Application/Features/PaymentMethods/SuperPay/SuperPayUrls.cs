using Microsoft.Extensions.Configuration;

namespace Application.Features.PaymentMethods.SuperPay
{
    /// <summary>
    /// Public addresses SuperPay is given, built from appsettings "ApiUrl" (https://yallascoot.com/ on the server).
    /// SuperPay only accepts the domain and webhook whitelisted for the merchant.
    /// </summary>
    public class SuperPayUrls
    {
        public SuperPayUrls(IConfiguration configuration)
        {
            var apiUrl = configuration["ApiUrl"];
            BaseUrl = (string.IsNullOrWhiteSpace(apiUrl) ? "https://yallascoot.com" : apiUrl).TrimEnd('/');
        }

        public string BaseUrl { get; }

        /// <summary>Whitelisted by SuperPay for Yalla Scoot; set it in the portal's callback settings.</summary>
        public string WebhookUrl => $"{BaseUrl}/api/payments/webhook";

        /// <summary>Where the checkout page sends the customer back. The app's webview closes when it reaches this path.</summary>
        public string ReturnUrl(int orderId) => $"{BaseUrl}/api/payments/superpay/return?orderId={orderId}";

        public const string ReturnPath = "/api/payments/superpay/return";
    }
}
