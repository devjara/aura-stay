using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TaxSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BorderNotice",
                schema: "core",
                table: "PropertyBilling",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LodgingTaxLaw",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sells",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "both");

            migrationBuilder.AddColumn<decimal>(
                name: "MealsPerGuestNight",
                schema: "core",
                table: "Properties",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MealsAmount",
                schema: "core",
                table: "Bookings",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Properties_MealsPerGuestNight",
                schema: "core",
                table: "Properties",
                sql: "[MealsPerGuestNight] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Meals",
                schema: "core",
                table: "Bookings",
                sql: "[MealsAmount] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Properties_MealsPerGuestNight",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Meals",
                schema: "core",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "BorderNotice",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "LodgingTaxLaw",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "Sells",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "MealsPerGuestNight",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "MealsAmount",
                schema: "core",
                table: "Bookings");
        }
    }
}
