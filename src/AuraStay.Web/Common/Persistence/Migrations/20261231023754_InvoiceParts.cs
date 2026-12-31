using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceParts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_InquiryId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_PaymentId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TableCheckId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.AddColumn<int>(
                name: "Part",
                schema: "core",
                table: "Invoices",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "BookingId", "Part" },
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InquiryId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "InquiryId", "Part" },
                unique: true,
                filter: "[InquiryId] IS NOT NULL AND [PaymentId] IS NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_PaymentId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "PaymentId", "Part" },
                unique: true,
                filter: "[PaymentId] IS NOT NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TableCheckId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "TableCheckId", "Part" },
                unique: true,
                filter: "[TableCheckId] IS NOT NULL AND [Status] = 'prepared'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_BookingId_Part",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_InquiryId_Part",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_PaymentId_Part",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TableCheckId_Part",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "Part",
                schema: "core",
                table: "Invoices");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InquiryId",
                schema: "core",
                table: "Invoices",
                column: "InquiryId",
                unique: true,
                filter: "[InquiryId] IS NOT NULL AND [PaymentId] IS NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_PaymentId",
                schema: "core",
                table: "Invoices",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TableCheckId",
                schema: "core",
                table: "Invoices",
                column: "TableCheckId",
                unique: true,
                filter: "[TableCheckId] IS NOT NULL AND [Status] = 'prepared'");
        }
    }
}
