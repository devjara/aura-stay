using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class JoinedTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "JoinedFirstSeat",
                schema: "restaurant",
                table: "RestaurantReservations",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TableSizes",
                schema: "restaurant",
                table: "RestaurantReservations",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantReservations_JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations",
                column: "JoinedIntoId",
                filter: "[JoinedIntoId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RestaurantReservations_Joined",
                schema: "restaurant",
                table: "RestaurantReservations",
                sql: "([JoinedIntoId] IS NULL AND [JoinedFirstSeat] IS NULL) OR ([JoinedIntoId] <> [Id] AND [JoinedFirstSeat] >= 1)");

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantReservations_RestaurantReservations_JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations",
                column: "JoinedIntoId",
                principalSchema: "restaurant",
                principalTable: "RestaurantReservations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantReservations_RestaurantReservations_JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantReservations_JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RestaurantReservations_Joined",
                schema: "restaurant",
                table: "RestaurantReservations");

            migrationBuilder.DropColumn(
                name: "JoinedFirstSeat",
                schema: "restaurant",
                table: "RestaurantReservations");

            migrationBuilder.DropColumn(
                name: "JoinedIntoId",
                schema: "restaurant",
                table: "RestaurantReservations");

            migrationBuilder.DropColumn(
                name: "TableSizes",
                schema: "restaurant",
                table: "RestaurantReservations");
        }
    }
}
