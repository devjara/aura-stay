using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IcalImportedBlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalUid",
                schema: "core",
                table: "ManualBlocks",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "IcalFeedId",
                schema: "core",
                table: "ManualBlocks",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManualBlocks_IcalFeedId",
                schema: "core",
                table: "ManualBlocks",
                column: "IcalFeedId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ManualBlocks_IcalFeed",
                schema: "core",
                table: "ManualBlocks",
                sql: "[IcalFeedId] IS NULL OR [Reason] = 'external_ical'");

            migrationBuilder.AddForeignKey(
                name: "FK_ManualBlocks_IcalFeeds_IcalFeedId",
                schema: "core",
                table: "ManualBlocks",
                column: "IcalFeedId",
                principalSchema: "core",
                principalTable: "IcalFeeds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Lo que guardaba la sincronización simulada (estado, «4 eventos»)
            // no corresponde a ningún bloqueo real: se vacía para que la
            // pantalla diga «pendiente» hasta la primera vuelta de verdad.
            migrationBuilder.Sql("UPDATE [core].[IcalFeeds] SET [LastSyncedAtUtc] = NULL, [LastSyncStatus] = NULL, [LastSyncError] = NULL, [LastEventCount] = 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ManualBlocks_IcalFeeds_IcalFeedId",
                schema: "core",
                table: "ManualBlocks");

            migrationBuilder.DropIndex(
                name: "IX_ManualBlocks_IcalFeedId",
                schema: "core",
                table: "ManualBlocks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ManualBlocks_IcalFeed",
                schema: "core",
                table: "ManualBlocks");

            migrationBuilder.DropColumn(
                name: "ExternalUid",
                schema: "core",
                table: "ManualBlocks");

            migrationBuilder.DropColumn(
                name: "IcalFeedId",
                schema: "core",
                table: "ManualBlocks");
        }
    }
}
