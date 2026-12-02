using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GuestCareChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GuestConversationArchives",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OpenedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    MessageCount = table.Column<int>(type: "int", nullable: false),
                    Transcript = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestConversationArchives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestConversationArchives_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GuestConversationArchives_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GuestConversations",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    LastMessageAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    StaffReadAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    GuestReadAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestConversations_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GuestConversations_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GuestPortalAccess",
                schema: "ops",
                columns: table => new
                {
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PinHash = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IssuedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    FailedAttempts = table.Column<int>(type: "int", nullable: false),
                    LockedUntilUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestPortalAccess", x => x.BookingId);
                    table.CheckConstraint("CK_GuestPortalAccess_Attempts", "[FailedAttempts] >= 0");
                    table.ForeignKey(
                        name: "FK_GuestPortalAccess_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GuestPortalAccess_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GuestMessages",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Author = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsInternal = table.Column<bool>(type: "bit", nullable: false),
                    StaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestMessages", x => x.Id);
                    table.CheckConstraint("CK_GuestMessages_Internal", "[IsInternal] = 0 OR [Author] = 'staff'");
                    table.CheckConstraint("CK_GuestMessages_Staff", "[StaffUserId] IS NULL OR [Author] = 'staff'");
                    table.ForeignKey(
                        name: "FK_GuestMessages_GuestConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalSchema: "ops",
                        principalTable: "GuestConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GuestMessages_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GuestMessages_Users_StaffUserId",
                        column: x => x.StaffUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GuestConversationArchives_BookingId",
                schema: "ops",
                table: "GuestConversationArchives",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GuestConversationArchives_PropertyId",
                schema: "ops",
                table: "GuestConversationArchives",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestConversations_BookingId",
                schema: "ops",
                table: "GuestConversations",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GuestConversations_PropertyId_LastMessageAtUtc",
                schema: "ops",
                table: "GuestConversations",
                columns: new[] { "PropertyId", "LastMessageAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestMessages_ConversationId_SentAtUtc",
                schema: "ops",
                table: "GuestMessages",
                columns: new[] { "ConversationId", "SentAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GuestMessages_PropertyId",
                schema: "ops",
                table: "GuestMessages",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestMessages_StaffUserId",
                schema: "ops",
                table: "GuestMessages",
                column: "StaffUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestPortalAccess_PropertyId",
                schema: "ops",
                table: "GuestPortalAccess",
                column: "PropertyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestConversationArchives",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "GuestMessages",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "GuestPortalAccess",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "GuestConversations",
                schema: "ops");
        }
    }
}
