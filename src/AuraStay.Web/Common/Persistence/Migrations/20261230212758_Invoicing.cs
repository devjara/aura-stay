using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Invoicing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Invoices",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TableCheckId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AccountName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AccountLabel = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Country = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    DocumentName = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IssuerTaxId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IssuerName = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    IssuerRegime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IssuerPostalCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CustomerKind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CustomerTaxId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CustomerName = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    CustomerRegime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CustomerUse = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CustomerPostalCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ForeignCountry = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: true),
                    ForeignTaxId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Currency = table.Column<string>(type: "nchar(3)", fixedLength: true, maxLength: 3, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    LodgingTaxAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DiscardedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DiscardedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invoices", x => x.Id);
                    table.CheckConstraint("CK_Invoices_Amounts", "[TotalAmount] > 0 AND [NetAmount] >= 0 AND [VatAmount] >= 0 AND [LodgingTaxAmount] >= 0 AND [TotalAmount] = [NetAmount] + [VatAmount] + [LodgingTaxAmount]");
                    table.CheckConstraint("CK_Invoices_Owner", "([BookingId] IS NULL AND [TableCheckId] IS NOT NULL) OR ([BookingId] IS NOT NULL AND [TableCheckId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_Invoices_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_TableChecks_TableCheckId",
                        column: x => x.TableCheckId,
                        principalSchema: "restaurant",
                        principalTable: "TableChecks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invoices_Users_DiscardedByUserId",
                        column: x => x.DiscardedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PropertyBilling",
                schema: "core",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Country = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    TaxId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LegalName = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Regime = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PostalCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyBilling", x => x.PropertyId);
                    table.ForeignKey(
                        name: "FK_PropertyBilling_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropertyBilling_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLines",
                schema: "core",
                columns: table => new
                {
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    LodgingTaxAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceLines", x => new { x.InvoiceId, x.Position });
                    table.ForeignKey(
                        name: "FK_InvoiceLines_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "core",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_BookingId",
                schema: "core",
                table: "Invoices",
                column: "BookingId",
                unique: true,
                filter: "[BookingId] IS NOT NULL AND [Status] <> 'discarded'");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_CreatedByUserId",
                schema: "core",
                table: "Invoices",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_DiscardedByUserId",
                schema: "core",
                table: "Invoices",
                column: "DiscardedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_PropertyId_CreatedAtUtc",
                schema: "core",
                table: "Invoices",
                columns: new[] { "PropertyId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TableCheckId",
                schema: "core",
                table: "Invoices",
                column: "TableCheckId",
                unique: true,
                filter: "[TableCheckId] IS NOT NULL AND [Status] <> 'discarded'");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBilling_UpdatedByUserId",
                schema: "core",
                table: "PropertyBilling",
                column: "UpdatedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceLines",
                schema: "core");

            migrationBuilder.DropTable(
                name: "PropertyBilling",
                schema: "core");

            migrationBuilder.DropTable(
                name: "Invoices",
                schema: "core");
        }
    }
}
