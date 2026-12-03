using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceOrderReversal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Charge",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Delivered",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Payment",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.AddColumn<Guid>(
                name: "RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReverseReason",
                schema: "ops",
                table: "ServiceOrders",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReversedAtUtc",
                schema: "ops",
                table: "ServiceOrders",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders",
                column: "RefundPaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrders_ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders",
                column: "ReversedByUserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Charge",
                schema: "ops",
                table: "ServiceOrders",
                sql: "[ChargeReference] IS NULL OR [State] IN ('delivered', 'reversed')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Delivered",
                schema: "ops",
                table: "ServiceOrders",
                sql: "([State] IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NOT NULL) OR ([State] NOT IN ('delivered', 'reversed') AND [DeliveredAtUtc] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Payment",
                schema: "ops",
                table: "ServiceOrders",
                sql: "[PaymentId] IS NULL OR [State] IN ('delivered', 'reversed')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Reversed",
                schema: "ops",
                table: "ServiceOrders",
                sql: "([State] = 'reversed' AND [ReverseReason] IS NOT NULL AND [ReversedAtUtc] IS NOT NULL AND [ReversedByUserId] IS NOT NULL) OR ([State] <> 'reversed' AND [ReverseReason] IS NULL AND [ReversedAtUtc] IS NULL AND [ReversedByUserId] IS NULL AND [RefundPaymentId] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrders_Payments_RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders",
                column: "RefundPaymentId",
                principalSchema: "core",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrders_Users_ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders",
                column: "ReversedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrders_Payments_RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrders_Users_ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrders_ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Charge",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Delivered",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Payment",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceOrders_Reversed",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropColumn(
                name: "RefundPaymentId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropColumn(
                name: "ReverseReason",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropColumn(
                name: "ReversedAtUtc",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.DropColumn(
                name: "ReversedByUserId",
                schema: "ops",
                table: "ServiceOrders");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Charge",
                schema: "ops",
                table: "ServiceOrders",
                sql: "[ChargeReference] IS NULL OR [State] = 'delivered'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Delivered",
                schema: "ops",
                table: "ServiceOrders",
                sql: "([State] = 'delivered' AND [DeliveredAtUtc] IS NOT NULL) OR ([State] <> 'delivered' AND [DeliveredAtUtc] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceOrders_Payment",
                schema: "ops",
                table: "ServiceOrders",
                sql: "[PaymentId] IS NULL OR [State] = 'delivered'");
        }
    }
}
