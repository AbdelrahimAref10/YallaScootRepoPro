using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VO_SiteContent",
                columns: table => new
                {
                    SiteContentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerAppStoreUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CustomerPlayStoreUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RiderAppStoreUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RiderPlayStoreUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BiographyTitleEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BiographyTitleDe = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BiographyTitleRu = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    BiographyBodyEn = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    BiographyBodyDe = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    BiographyBodyRu = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    BiographyImageUrls = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    LastModifiedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VO_SiteContent", x => x.SiteContentId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VO_SiteContent");
        }
    }
}
