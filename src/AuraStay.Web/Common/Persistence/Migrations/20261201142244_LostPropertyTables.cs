using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LostPropertyTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LostItems",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsHighValue = table.Column<bool>(type: "bit", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Area = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    FoundBy = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    FoundAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RetentionDays = table.Column<int>(type: "int", nullable: false),
                    StorageLocation = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NotifiedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    NotifyChannel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    NotificationMessage = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ClaimedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DeliveryMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    ReceivedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReceiverIdentification = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ClaimNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DisposedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    DisposalReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LostItems", x => x.Id);
                    table.CheckConstraint("CK_LostItems_Claim", "[ClaimedAtUtc] IS NULL OR ([ReceivedBy] IS NOT NULL AND [ReceiverIdentification] IS NOT NULL AND [DeliveryMethod] IS NOT NULL)");
                    table.CheckConstraint("CK_LostItems_Closed", "[ClaimedAtUtc] IS NULL OR [DisposedAtUtc] IS NULL");
                    table.CheckConstraint("CK_LostItems_Disposal", "[DisposedAtUtc] IS NULL OR [DisposalReason] IS NOT NULL");
                    table.CheckConstraint("CK_LostItems_Place", "([UnitId] IS NULL AND [Area] IS NOT NULL) OR ([UnitId] IS NOT NULL AND [Area] IS NULL)");
                    table.CheckConstraint("CK_LostItems_Retention", "[RetentionDays] IN (30, 60, 90)");
                    table.ForeignKey(
                        name: "FK_LostItems_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LostItems_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LostItems_Units_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "core",
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LostItemPhotos",
                schema: "ops",
                columns: table => new
                {
                    LostItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Data = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LostItemPhotos", x => x.LostItemId);
                    table.ForeignKey(
                        name: "FK_LostItemPhotos_LostItems_LostItemId",
                        column: x => x.LostItemId,
                        principalSchema: "ops",
                        principalTable: "LostItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_BookingId",
                schema: "ops",
                table: "LostItems",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_PropertyId_Code",
                schema: "ops",
                table: "LostItems",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_PropertyId_FoundAtUtc",
                schema: "ops",
                table: "LostItems",
                columns: new[] { "PropertyId", "FoundAtUtc" },
                filter: "[ClaimedAtUtc] IS NULL AND [DisposedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_UnitId",
                schema: "ops",
                table: "LostItems",
                column: "UnitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LostItemPhotos",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "LostItems",
                schema: "ops");
        }
    }
}
