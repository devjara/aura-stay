using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RefundApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByUserId",
                schema: "core",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ApprovedByUserId",
                schema: "core",
                table: "Payments",
                column: "ApprovedByUserId",
                filter: "[ApprovedByUserId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Users_ApprovedByUserId",
                schema: "core",
                table: "Payments",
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
                name: "FK_Payments_Users_ApprovedByUserId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ApprovedByUserId",
                schema: "core",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                schema: "core",
                table: "Payments");
        }
    }
}
