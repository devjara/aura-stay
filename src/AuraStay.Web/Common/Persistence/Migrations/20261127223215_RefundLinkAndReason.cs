using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RefundLinkAndReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RefundReason",
                schema: "core",
                table: "Payments",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RefundsPaymentId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_RefundsPaymentId",
                schema: "core",
                table: "Payments",
                column: "RefundsPaymentId",
                filter: "[RefundsPaymentId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Payments_RefundsPaymentId",
                schema: "core",
                table: "Payments",
                column: "RefundsPaymentId",
                principalSchema: "core",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Payments_RefundsPaymentId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_RefundsPaymentId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RefundReason",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RefundsPaymentId",
                schema: "core",
                table: "Payments");
        }
    }
}
