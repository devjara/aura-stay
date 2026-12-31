using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceLineTaxes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "LodgingTaxPercent",
                schema: "core",
                table: "Bookings",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxRatePercent",
                schema: "core",
                table: "Bookings",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InvoiceLineTaxes",
                schema: "core",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    BaseAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLineTaxes", x => new { x.InvoiceId, x.Position, x.Kind, x.Rate });
                    table.CheckConstraint("CK_InvoiceLineTaxes_Amounts", "[BaseAmount] >= 0 AND [Amount] >= 0 AND [Rate] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_InvoiceLineTaxes_InvoiceLines_InvoiceId_Position",
                        columns: x => new { x.InvoiceId, x.Position },
                        principalSchema: "core",
                        principalTable: "InvoiceLines",
                        principalColumns: new[] { "InvoiceId", "Position" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE b SET
                    TaxRatePercent = CASE WHEN ABS(b.TaxAmount - x.Taxed * p.TaxRatePercent / 100) <= 0.01 THEN p.TaxRatePercent WHEN ABS(b.TaxAmount - x.Taxed * ROUND(b.TaxAmount / NULLIF(x.Taxed, 0) * 100, 0) / 100) <= 0.01 THEN ROUND(b.TaxAmount / NULLIF(x.Taxed, 0) * 100, 0) END,
                    LodgingTaxPercent = CASE WHEN b.LodgingTaxAmount = 0 THEN 0 ELSE CASE WHEN ABS(b.LodgingTaxAmount - x.Room * p.LodgingTaxPercent / 100) <= 0.01 THEN p.LodgingTaxPercent WHEN ABS(b.LodgingTaxAmount - x.Room * ROUND(b.LodgingTaxAmount / NULLIF(x.Room, 0) * 100, 0) / 100) <= 0.01 THEN ROUND(b.LodgingTaxAmount / NULLIF(x.Room, 0) * 100, 0) END END
                FROM core.Bookings b JOIN core.Properties p ON p.Id = b.PropertyId
                CROSS APPLY (SELECT b.SubtotalAmount - b.DiscountAmount AS Room, b.SubtotalAmount - b.DiscountAmount + b.AddonsAmount AS Taxed) x;
                INSERT INTO core.InvoiceLineTaxes (InvoiceId, Position, Kind, Rate, BaseAmount, Amount)
                SELECT l.InvoiceId, l.Position, ''vat'', COALESCE(CASE WHEN ABS(l.VatAmount - l.NetAmount * p.TaxRatePercent / 100) <= 0.02 THEN p.TaxRatePercent WHEN ABS(l.VatAmount - l.NetAmount * ROUND(l.VatAmount / NULLIF(l.NetAmount, 0) * 100, 0) / 100) <= 0.02 THEN ROUND(l.VatAmount / NULLIF(l.NetAmount, 0) * 100, 0) END, ROUND(l.VatAmount / NULLIF(l.NetAmount, 0) * 100, 2), 0), l.NetAmount, l.VatAmount
                FROM core.InvoiceLines l JOIN core.Invoices i ON i.Id = l.InvoiceId JOIN core.Properties p ON p.Id = i.PropertyId;
                INSERT INTO core.InvoiceLineTaxes (InvoiceId, Position, Kind, Rate, BaseAmount, Amount)
                SELECT l.InvoiceId, l.Position, ''lodging_tax'', COALESCE(CASE WHEN ABS(l.LodgingTaxAmount - l.NetAmount * p.LodgingTaxPercent / 100) <= 0.02 THEN p.LodgingTaxPercent WHEN ABS(l.LodgingTaxAmount - l.NetAmount * ROUND(l.LodgingTaxAmount / NULLIF(l.NetAmount, 0) * 100, 0) / 100) <= 0.02 THEN ROUND(l.LodgingTaxAmount / NULLIF(l.NetAmount, 0) * 100, 0) END, ROUND(l.LodgingTaxAmount / NULLIF(l.NetAmount, 0) * 100, 2), 0), l.NetAmount, l.LodgingTaxAmount
                FROM core.InvoiceLines l JOIN core.Invoices i ON i.Id = l.InvoiceId JOIN core.Properties p ON p.Id = i.PropertyId WHERE l.LodgingTaxAmount > 0;
                ');
                """);

            migrationBuilder.DropColumn(
                name: "LodgingTaxAmount",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_TaxRates",
                schema: "core",
                table: "Bookings",
                sql: "[TaxRatePercent] BETWEEN 0 AND 100 AND [LodgingTaxPercent] BETWEEN 0 AND 100");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_TaxRates",
                schema: "core",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "LodgingTaxPercent",
                schema: "core",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "TaxRatePercent",
                schema: "core",
                table: "Bookings");

            migrationBuilder.AddColumn<decimal>(
                name: "LodgingTaxAmount",
                schema: "core",
                table: "InvoiceLines",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                schema: "core",
                table: "InvoiceLines",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE l SET
                    VatAmount = COALESCE((SELECT SUM(t.Amount) FROM core.InvoiceLineTaxes t WHERE t.InvoiceId = l.InvoiceId AND t.Position = l.Position AND t.Kind = ''vat''), 0),
                    LodgingTaxAmount = COALESCE((SELECT SUM(t.Amount) FROM core.InvoiceLineTaxes t WHERE t.InvoiceId = l.InvoiceId AND t.Position = l.Position AND t.Kind = ''lodging_tax''), 0)
                FROM core.InvoiceLines l;
                ');
                """);

            migrationBuilder.DropTable(
                name: "InvoiceLineTaxes",
                schema: "core");
        }
    }
}
