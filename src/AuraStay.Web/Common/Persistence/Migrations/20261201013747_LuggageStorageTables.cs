using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LuggageStorageTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ops");

            migrationBuilder.CreateTable(
                name: "LuggageTags",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LuggageTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LuggageTags_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StorageRacks",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Area = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageRacks", x => x.Id);
                    table.CheckConstraint("CK_StorageRacks_Capacity", "[Capacity] >= 1");
                    table.ForeignKey(
                        name: "FK_StorageRacks_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LuggageTickets",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    GuestName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GuestPhone = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WristbandId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    StorageRackId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Moment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ReceivedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeliveredAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    PartialReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LuggageTickets", x => x.Id);
                    table.CheckConstraint("CK_LuggageTickets_Delivered", "[DeliveredAtUtc] IS NULL OR [DeliveredAtUtc] >= [ReceivedAtUtc]");
                    table.ForeignKey(
                        name: "FK_LuggageTickets_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LuggageTickets_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LuggageTickets_StorageRacks_StorageRackId",
                        column: x => x.StorageRackId,
                        principalSchema: "ops",
                        principalTable: "StorageRacks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LuggagePieces",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LuggageTicketId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsFragile = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    VerifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LuggagePieces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LuggagePieces_LuggageTickets_LuggageTicketId",
                        column: x => x.LuggageTicketId,
                        principalSchema: "ops",
                        principalTable: "LuggageTickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LuggagePieces_LuggageTicketId_Tag",
                schema: "ops",
                table: "LuggagePieces",
                columns: new[] { "LuggageTicketId", "Tag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LuggagePieces_Tag",
                schema: "ops",
                table: "LuggagePieces",
                column: "Tag");

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTags_PropertyId_Code",
                schema: "ops",
                table: "LuggageTags",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_BookingId",
                schema: "ops",
                table: "LuggageTickets",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_PropertyId_Code",
                schema: "ops",
                table: "LuggageTickets",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_PropertyId_ReceivedAtUtc",
                schema: "ops",
                table: "LuggageTickets",
                columns: new[] { "PropertyId", "ReceivedAtUtc" },
                filter: "[DeliveredAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LuggageTickets_StorageRackId",
                schema: "ops",
                table: "LuggageTickets",
                column: "StorageRackId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageRacks_PropertyId_Area_Name",
                schema: "ops",
                table: "StorageRacks",
                columns: new[] { "PropertyId", "Area", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LuggagePieces",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "LuggageTags",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "LuggageTickets",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "StorageRacks",
                schema: "ops");
        }
    }
}
