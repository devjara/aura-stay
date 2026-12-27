using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AutomaticMarketPricesAndEventTaxes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TaxRatePercent",
                schema: "events",
                table: "PrivateEventInquiries",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckedAtUtc",
                schema: "core",
                table: "Competitors",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceToken",
                schema: "core",
                table: "Competitors",
                type: "varchar(300)",
                unicode: false,
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PrivateEventInquiries_Tax",
                schema: "events",
                table: "PrivateEventInquiries",
                sql: "[TaxRatePercent] BETWEEN 0 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PrivateEventInquiries_Tax",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "TaxRatePercent",
                schema: "events",
                table: "PrivateEventInquiries");

            migrationBuilder.DropColumn(
                name: "CheckedAtUtc",
                schema: "core",
                table: "Competitors");

            migrationBuilder.DropColumn(
                name: "SourceToken",
                schema: "core",
                table: "Competitors");
        }
    }
}
