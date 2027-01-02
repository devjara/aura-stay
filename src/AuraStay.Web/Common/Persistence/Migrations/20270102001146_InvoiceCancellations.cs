using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceCancellations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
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

            migrationBuilder.AddColumn<bool>(
                name: "IsSuperseded",
                schema: "core",
                table: "Invoices",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "InvoiceCancellations",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReplacementInvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    State = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SignedFile = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Receipt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AnsweredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsExpired = table.Column<bool>(type: "bit", nullable: false),
                    Problem = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    KeptAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    KeptByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceCancellations", x => x.Id);
                    table.CheckConstraint("CK_InvoiceCancellations_State", "([State] IN ('sending', 'asking') AND [NextAttemptAtUtc] IS NOT NULL) OR ([State] = 'held' AND [NextAttemptAtUtc] IS NULL AND [ReplacementInvoiceId] IS NOT NULL) OR ([State] IN ('refused', 'failed', 'kept', 'cancelled') AND [NextAttemptAtUtc] IS NULL AND [AnsweredAtUtc] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InvoiceCancellations_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "core",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvoiceCancellations_Invoices_ReplacementInvoiceId",
                        column: x => x.ReplacementInvoiceId,
                        principalSchema: "core",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCancellations_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCancellations_Users_KeptByUserId",
                        column: x => x.KeptByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCancellations_Users_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "BookingId", "Part" },
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_InquiryId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "InquiryId", "Part" },
                unique: true,
                filter: "[InquiryId] IS NOT NULL AND [PaymentId] IS NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_PaymentId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "PaymentId", "Part" },
                unique: true,
                filter: "[PaymentId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TableCheckId_Part",
                schema: "core",
                table: "Invoices",
                columns: new[] { "TableCheckId", "Part" },
                unique: true,
                filter: "[TableCheckId] IS NOT NULL AND [Status] = 'prepared' AND [IsSuperseded] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_InvoiceId_RequestedAtUtc",
                schema: "core",
                table: "InvoiceCancellations",
                columns: new[] { "InvoiceId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_KeptByUserId",
                schema: "core",
                table: "InvoiceCancellations",
                column: "KeptByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_NextAttemptAtUtc",
                schema: "core",
                table: "InvoiceCancellations",
                column: "NextAttemptAtUtc",
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_PropertyId",
                schema: "core",
                table: "InvoiceCancellations",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_ReplacementInvoiceId",
                schema: "core",
                table: "InvoiceCancellations",
                column: "ReplacementInvoiceId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCancellations_RequestedByUserId",
                schema: "core",
                table: "InvoiceCancellations",
                column: "RequestedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_InvoiceCancellations_Moving",
                schema: "core",
                table: "InvoiceCancellations",
                column: "InvoiceId",
                unique: true,
                filter: "[State] IN ('held', 'sending', 'asking')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceCancellations",
                schema: "core");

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
                name: "IsSuperseded",
                schema: "core",
                table: "Invoices");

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
    }
}
