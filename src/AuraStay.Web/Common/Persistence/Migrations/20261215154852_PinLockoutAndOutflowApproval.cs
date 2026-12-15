using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PinLockoutAndOutflowApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedPinAttempts",
                schema: "auth",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PinLockedAtUtc",
                schema: "auth",
                table: "Users",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashOutflows_ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows",
                column: "ApprovedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_CashOutflows_Users_ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows",
                column: "ApprovedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CashOutflows_Users_ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows");

            migrationBuilder.DropIndex(
                name: "IX_CashOutflows_ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows");

            migrationBuilder.DropColumn(
                name: "FailedPinAttempts",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PinLockedAtUtc",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                schema: "ops",
                table: "CashOutflows");
        }
    }
}
