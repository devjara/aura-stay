using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InvoicePdfRequest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PdfRequestNotes",
                schema: "core",
                table: "PropertyBilling",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PdfRequestedAtUtc",
                schema: "core",
                table: "PropertyBilling",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBilling_PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling",
                column: "PdfRequestedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_PropertyBilling_Users_PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling",
                column: "PdfRequestedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PropertyBilling_Users_PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropIndex(
                name: "IX_PropertyBilling_PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "PdfRequestNotes",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "PdfRequestedAtUtc",
                schema: "core",
                table: "PropertyBilling");

            migrationBuilder.DropColumn(
                name: "PdfRequestedByUserId",
                schema: "core",
                table: "PropertyBilling");
        }
    }
}
