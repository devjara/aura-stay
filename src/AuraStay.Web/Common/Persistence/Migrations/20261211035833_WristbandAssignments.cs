using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WristbandAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WristbandAssignments",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LuggageTagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingGuestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    AssignedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReturnedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReturnedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WristbandAssignments", x => x.Id);
                    table.CheckConstraint("CK_WristbandAssignments_Returned", "[ReturnedAtUtc] IS NULL OR [ReturnedAtUtc] >= [AssignedAtUtc]");
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_BookingGuests_BookingGuestId",
                        column: x => x.BookingGuestId,
                        principalSchema: "core",
                        principalTable: "BookingGuests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_LuggageTags_LuggageTagId",
                        column: x => x.LuggageTagId,
                        principalSchema: "ops",
                        principalTable: "LuggageTags",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_Users_AssignedByUserId",
                        column: x => x.AssignedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WristbandAssignments_Users_ReturnedByUserId",
                        column: x => x.ReturnedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_AssignedByUserId",
                schema: "ops",
                table: "WristbandAssignments",
                column: "AssignedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_BookingGuestId",
                schema: "ops",
                table: "WristbandAssignments",
                column: "BookingGuestId");

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_BookingId_ReturnedAtUtc",
                schema: "ops",
                table: "WristbandAssignments",
                columns: new[] { "BookingId", "ReturnedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_LuggageTagId",
                schema: "ops",
                table: "WristbandAssignments",
                column: "LuggageTagId",
                unique: true,
                filter: "[ReturnedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_PropertyId",
                schema: "ops",
                table: "WristbandAssignments",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_WristbandAssignments_ReturnedByUserId",
                schema: "ops",
                table: "WristbandAssignments",
                column: "ReturnedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WristbandAssignments",
                schema: "ops");
        }
    }
}
