using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PropertyWebsiteUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WebsiteUrl",
                schema: "core",
                table: "Properties",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WebsiteUrl",
                schema: "core",
                table: "Properties");
        }
    }
}
