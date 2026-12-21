namespace Domain.Enums
{
    public enum PaymentMethod
    {
        Cash = 0,
        /// <summary>Online card payment through the SuperPay gateway. Id 1 was PayPal until 2026-12; old PayPal orders keep it.</summary>
        Card = 1
    }
}

