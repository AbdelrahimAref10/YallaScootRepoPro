using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BilingualDashboardNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MessageAr",
                table: "VO_MerchantNotification",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleAr",
                table: "VO_MerchantNotification",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MessageAr",
                table: "VO_AdminNotification",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleAr",
                table: "VO_AdminNotification",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MessageAr",
                table: "VO_MerchantNotification");

            migrationBuilder.DropColumn(
                name: "TitleAr",
                table: "VO_MerchantNotification");

            migrationBuilder.DropColumn(
                name: "MessageAr",
                table: "VO_AdminNotification");

            migrationBuilder.DropColumn(
                name: "TitleAr",
                table: "VO_AdminNotification");
        }
    }
}
