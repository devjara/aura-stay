using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LodgingTax : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LodgingTaxMode",
                schema: "core",
                table: "Properties",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "none");

            migrationBuilder.AddColumn<decimal>(
                name: "LodgingTaxPercent",
                schema: "core",
                table: "Properties",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "LodgingTaxAmount",
                schema: "core",
                table: "Bookings",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Properties_LodgingTax",
                schema: "core",
                table: "Properties",
                sql: "([LodgingTaxMode] = 'none' AND [LodgingTaxPercent] = 0) OR ([LodgingTaxMode] IN ('included', 'added') AND [LodgingTaxPercent] > 0 AND [LodgingTaxPercent] <= 100)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_LodgingTax",
                schema: "core",
                table: "Bookings",
                sql: "[LodgingTaxAmount] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Properties_LodgingTax",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_LodgingTax",
                schema: "core",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "LodgingTaxMode",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "LodgingTaxPercent",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "LodgingTaxAmount",
                schema: "core",
                table: "Bookings");
        }
    }
}
