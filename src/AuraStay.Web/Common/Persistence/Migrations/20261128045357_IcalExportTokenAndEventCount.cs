using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IcalExportTokenAndEventCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IcalExportToken",
                schema: "core",
                table: "Units",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastEventCount",
                schema: "core",
                table: "IcalFeeds",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Units_IcalExportToken",
                schema: "core",
                table: "Units",
                column: "IcalExportToken",
                unique: true,
                filter: "[IcalExportToken] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Units_IcalExportToken",
                schema: "core",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "IcalExportToken",
                schema: "core",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "LastEventCount",
                schema: "core",
                table: "IcalFeeds");
        }
    }
}
