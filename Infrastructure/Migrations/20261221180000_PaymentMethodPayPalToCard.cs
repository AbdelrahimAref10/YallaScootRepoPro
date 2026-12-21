using Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <summary>
    /// Data only: payment method 1 is now card payment through SuperPay (PayPal is gone). Renames its row while it
    /// still carries the PayPal name, and pre-fills the SuperPay test merchant code. Nothing else changes; the API
    /// key and Secure Hash Key are entered by the admin.
    /// </summary>
    [DbContext(typeof(DatabaseContext))]
    [Migration("20261221180000_PaymentMethodPayPalToCard")]
    public partial class PaymentMethodPayPalToCard : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [VO_PaymentMethodSetting]
SET [NameEn] = N'Bank card', [NameAr] = N'بطاقة بنكية', [UpdatedAt] = GETDATE(), [UpdatedBy] = N'System'
WHERE [Method] = 1 AND ([NameEn] LIKE N'%PayPal%' OR [NameAr] LIKE N'%PayPal%');
IF NOT EXISTS (SELECT 1 FROM [VO_AppSetting] WHERE [Key] = N'SuperPay.MerchantCode')
    INSERT INTO [VO_AppSetting] ([Key], [Value], [UpdatedAt], [UpdatedBy])
    VALUES (N'SuperPay.MerchantCode', N'Yalla_Scoot_TST', GETDATE(), N'System');
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
