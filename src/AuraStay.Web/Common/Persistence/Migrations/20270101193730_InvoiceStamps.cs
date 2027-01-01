using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoiceStamps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvoiceStamps",
                schema: "core",
                columns: table => new
                {
                    InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    State = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SendKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SignedFile = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IssuedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    IsTest = table.Column<bool>(type: "bit", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    StampedFile = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FiscalId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    StampedAt = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceStamps", x => x.InvoiceId);
                    table.CheckConstraint("CK_InvoiceStamps_Stamped", "([State] = 'stamped' AND [StampedFile] IS NOT NULL AND [FiscalId] IS NOT NULL AND [StampedAt] IS NOT NULL) OR ([State] <> 'stamped' AND [StampedFile] IS NULL AND [FiscalId] IS NULL AND [StampedAt] IS NULL)");
                    table.ForeignKey(
                        name: "FK_InvoiceStamps_Invoices_InvoiceId",
                        column: x => x.InvoiceId,
                        principalSchema: "core",
                        principalTable: "Invoices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvoiceStamps_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvoiceStamps_Users_RequestedByUserId",
                        column: x => x.RequestedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStamps_FiscalId",
                schema: "core",
                table: "InvoiceStamps",
                column: "FiscalId",
                unique: true,
                filter: "[FiscalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStamps_NextAttemptAtUtc",
                schema: "core",
                table: "InvoiceStamps",
                column: "NextAttemptAtUtc",
                filter: "[NextAttemptAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStamps_PropertyId",
                schema: "core",
                table: "InvoiceStamps",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceStamps_RequestedByUserId",
                schema: "core",
                table: "InvoiceStamps",
                column: "RequestedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceStamps",
                schema: "core");
        }
    }
}
