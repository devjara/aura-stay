using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceCustomerData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvoiceCustomerData",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TableCheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InquiryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkToken = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true, collation: "Latin1_General_BIN2"),
                    LinkChannel = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    LinkSentAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LinkExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    LinkSentByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Place = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: true),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    CustomerKind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Residence = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Regime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PostalCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    Origin = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceCustomerData", x => x.Id);
                    table.CheckConstraint("CK_InvoiceCustomerData_Link", "[LinkToken] IS NULL OR ([LinkChannel] IS NOT NULL AND [LinkSentAtUtc] IS NOT NULL AND [LinkExpiresAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_InvoiceCustomerData_Owner", "(CASE WHEN [BookingId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [TableCheckId] IS NULL THEN 0 ELSE 1 END) + (CASE WHEN [InquiryId] IS NULL THEN 0 ELSE 1 END) = 1 AND ([PaymentId] IS NULL OR [InquiryId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "core",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_PrivateEventInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalSchema: "events",
                        principalTable: "PrivateEventInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_TableChecks_TableCheckId",
                        column: x => x.TableCheckId,
                        principalSchema: "restaurant",
                        principalTable: "TableChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceCustomerData_Users_LinkSentByUserId",
                        column: x => x.LinkSentByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_BookingId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_InquiryId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "InquiryId",
                unique: true,
                filter: "[InquiryId] IS NOT NULL AND [PaymentId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_LinkSentByUserId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "LinkSentByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_LinkToken",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "LinkToken",
                unique: true,
                filter: "[LinkToken] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_PaymentId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "PaymentId",
                unique: true,
                filter: "[PaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_PropertyId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceCustomerData_TableCheckId",
                schema: "core",
                table: "InvoiceCustomerData",
                column: "TableCheckId",
                unique: true,
                filter: "[TableCheckId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceCustomerData",
                schema: "core");
        }
    }
}
