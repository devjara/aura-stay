using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LuggageTicketAuthors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets",
                column: "DeliveredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets",
                column: "ReceivedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_LuggageTickets_Users_DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets",
                column: "DeliveredByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LuggageTickets_Users_ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets",
                column: "ReceivedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LuggageTickets_Users_DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets");

            migrationBuilder.DropForeignKey(
                name: "FK_LuggageTickets_Users_ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets");

            migrationBuilder.DropIndex(
                name: "IX_LuggageTickets_DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets");

            migrationBuilder.DropIndex(
                name: "IX_LuggageTickets_ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets");

            migrationBuilder.DropColumn(
                name: "DeliveredByUserId",
                schema: "ops",
                table: "LuggageTickets");

            migrationBuilder.DropColumn(
                name: "ReceivedByUserId",
                schema: "ops",
                table: "LuggageTickets");
        }
    }
}
