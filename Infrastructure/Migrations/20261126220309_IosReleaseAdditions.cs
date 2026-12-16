using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IosReleaseAdditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VO_AppSetting",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VO_AppSetting", x => x.Key);
                });

            migrationBuilder.CreateTable(
                name: "VO_PanicAlert",
                columns: table => new
                {
                    PanicAlertId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    OrderId = table.Column<int>(type: "int", nullable: true),
                    Latitude = table.Column<double>(type: "float", nullable: true),
                    Longitude = table.Column<double>(type: "float", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResolvedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VO_PanicAlert", x => x.PanicAlertId);
                    table.ForeignKey(
                        name: "FK_VO_PanicAlert_VO_Customer_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "VO_Customer",
                        principalColumn: "CustomerId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VO_PanicAlert_VO_Order_OrderId",
                        column: x => x.OrderId,
                        principalTable: "VO_Order",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "VO_PaymentMethodSetting",
                columns: table => new
                {
                    PaymentMethodSettingId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Method = table.Column<int>(type: "int", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VO_PaymentMethodSetting", x => x.PaymentMethodSettingId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VO_PanicAlert_CustomerId",
                table: "VO_PanicAlert",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_VO_PanicAlert_OrderId",
                table: "VO_PanicAlert",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_VO_PanicAlert_Status_CreatedAt",
                table: "VO_PanicAlert",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_VO_PaymentMethodSetting_Method",
                table: "VO_PaymentMethodSetting",
                column: "Method",
                unique: true);

            // Seed rows. The tables are new, but IF NOT EXISTS keeps a re-run harmless.
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [VO_PaymentMethodSetting] WHERE [Method] = 0)
    INSERT INTO [VO_PaymentMethodSetting] ([Method], [NameEn], [NameAr], [IsEnabled], [SortOrder], [UpdatedAt], [UpdatedBy])
    VALUES (0, N'Cash', N'نقداً', 1, 1, GETDATE(), N'System');
IF NOT EXISTS (SELECT 1 FROM [VO_PaymentMethodSetting] WHERE [Method] = 1)
    INSERT INTO [VO_PaymentMethodSetting] ([Method], [NameEn], [NameAr], [IsEnabled], [SortOrder], [UpdatedAt], [UpdatedBy])
    VALUES (1, N'E-wallet (PayPal)', N'محفظة إلكترونية (PayPal)', 1, 2, GETDATE(), N'System');
IF NOT EXISTS (SELECT 1 FROM [VO_AppSetting] WHERE [Key] = N'EmergencyPhone')
    INSERT INTO [VO_AppSetting] ([Key], [Value], [UpdatedAt], [UpdatedBy])
    VALUES (N'EmergencyPhone', N'', GETDATE(), N'System');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VO_AppSetting");

            migrationBuilder.DropTable(
                name: "VO_PanicAlert");

            migrationBuilder.DropTable(
                name: "VO_PaymentMethodSetting");
        }
    }
}
