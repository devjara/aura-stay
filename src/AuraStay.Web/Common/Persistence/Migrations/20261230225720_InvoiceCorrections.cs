using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceCorrections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TableCheckId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoices_Owner",
                schema: "core",
                table: "Invoices");

            migrationBuilder.AddColumn<string>(
                name: "Events",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "at_end");

            migrationBuilder.AddColumn<string>(
                name: "GlobalPeriod",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "month");

            migrationBuilder.AddColumn<DateTime>(
                name: "SealCheckedAtUtc",
                schema: "core",
                table: "PropertyBilling",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SealExpiresAtUtc",
                schema: "core",
                table: "PropertyBilling",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SealSerial",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SealTaxId",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelReason",
                schema: "core",
                table: "Invoices",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAtUtc",
                schema: "core",
                table: "Invoices",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledByUserId",
                schema: "core",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InquiryId",
                schema: "core",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OriginalInvoiceId",
                schema: "core",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                schema: "core",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Period",
                schema: "core",
                table: "Invoices",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodFrom",
                schema: "core",
                table: "Invoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodTo",
                schema: "core",
                table: "Invoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                schema: "core",
                table: "Invoices",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "invoice");

            migrationBuilder.AddColumn<string>(
                name: "AccountLabel",
                schema: "core",
                table: "InvoiceLines",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccountName",
                schema: "core",
                table: "InvoiceLines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BookingId",
                schema: "core",
                table: "InvoiceLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "InquiryId",
                schema: "core",
                table: "InvoiceLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentId",
                schema: "core",
                table: "InvoiceLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TableCheckId",
                schema: "core",
                table: "InvoiceLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBilling_SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling",
                column: "SealCheckedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CancelledByUserId",
                schema: "core",
                table: "Invoices",
                column: "CancelledByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InquiryId",
                schema: "core",
                table: "Invoices",
                column: "InquiryId",
                unique: true,
                filter: "[InquiryId] IS NOT NULL AND [PaymentId] IS NULL AND [Status] = 'prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_OriginalInvoiceId",
                schema: "core",
                table: "Invoices",
                column: "OriginalInvoiceId");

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

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoices_Owner",
                schema: "core",
                table: "Invoices",
                sql: "([Type] = 'invoice' AND (CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1 AND ([PaymentId] IS NULL OR [InquiryId] IS NOT NULL)) OR ([Type] = 'global' AND [BookingId] IS NULL AND [TableCheckId] IS NULL AND [InquiryId] IS NULL AND [PaymentId] IS NULL AND [Period] IS NOT NULL AND [PeriodFrom] IS NOT NULL AND [PeriodTo] >= [PeriodFrom]) OR ([Type] = 'credit_note' AND [BookingId] IS NULL AND [TableCheckId] IS NULL AND [InquiryId] IS NULL AND [PaymentId] IS NOT NULL AND [OriginalInvoiceId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_BookingId",
                schema: "core",
                table: "InvoiceLines",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_InquiryId",
                schema: "core",
                table: "InvoiceLines",
                column: "InquiryId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_PaymentId",
                schema: "core",
                table: "InvoiceLines",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLines_TableCheckId",
                schema: "core",
                table: "InvoiceLines",
                column: "TableCheckId");

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLines_Bookings_BookingId",
                schema: "core",
                table: "InvoiceLines",
                column: "BookingId",
                principalSchema: "core",
                principalTable: "Bookings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLines_Payments_PaymentId",
                schema: "core",
                table: "InvoiceLines",
                column: "PaymentId",
                principalSchema: "core",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLines_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "InvoiceLines",
                column: "InquiryId",
                principalSchema: "events",
                principalTable: "PrivateEventInquiries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_InvoiceLines_TableChecks_TableCheckId",
                schema: "core",
                table: "InvoiceLines",
                column: "TableCheckId",
                principalSchema: "restaurant",
                principalTable: "TableChecks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Invoices_OriginalInvoiceId",
                schema: "core",
                table: "Invoices",
                column: "OriginalInvoiceId",
                principalSchema: "core",
                principalTable: "Invoices",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Payments_PaymentId",
                schema: "core",
                table: "Invoices",
                column: "PaymentId",
                principalSchema: "core",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "Invoices",
                column: "InquiryId",
                principalSchema: "events",
                principalTable: "PrivateEventInquiries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_Users_CancelledByUserId",
                schema: "core",
                table: "Invoices",
                column: "CancelledByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PropertyBilling_Users_SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling",
                column: "SealCheckedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLines_Bookings_BookingId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLines_Payments_PaymentId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLines_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_InvoiceLines_TableChecks_TableCheckId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Invoices_OriginalInvoiceId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Payments_PaymentId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_PrivateEventInquiries_InquiryId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_Users_CancelledByUserId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_PropertyBilling_Users_SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropIndex(
                name: "IX_PropertyBilling_SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_CancelledByUserId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_InquiryId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_OriginalInvoiceId",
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

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoices_Owner",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLines_BookingId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLines_InquiryId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLines_PaymentId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropIndex(
                name: "IX_InvoiceLines_TableCheckId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "Events",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "GlobalPeriod",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "SealCheckedAtUtc",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "SealCheckedByUserId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "SealExpiresAtUtc",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "SealSerial",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "SealTaxId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "CancelReason",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "CancelledAtUtc",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "CancelledByUserId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "InquiryId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "OriginalInvoiceId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "Period",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "PeriodFrom",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "PeriodTo",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "Type",
                schema: "core",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "AccountLabel",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "AccountName",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "BookingId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "InquiryId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.DropColumn(
                name: "TableCheckId",
                schema: "core",
                table: "InvoiceLines");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] <> 'discarded'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TableCheckId",
                schema: "core",
                table: "Invoices",
                column: "TableCheckId",
                unique: true,
                filter: "[TableCheckId] IS NOT NULL AND [Status] <> 'discarded'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoices_Owner",
                schema: "core",
                table: "Invoices",
                sql: "([BookingId] IS NULL AND [TableCheckId] IS NOT NULL) OR ([BookingId] IS NOT NULL AND [TableCheckId] IS NULL)");
        }
    }
}
