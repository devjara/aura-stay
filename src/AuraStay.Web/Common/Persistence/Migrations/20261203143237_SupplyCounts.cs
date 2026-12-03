using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplyCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplyCounts",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CommandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Blind = table.Column<bool>(type: "bit", nullable: false),
                    CounterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CounterName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplyCounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplyCounts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyCounts_Users_CounterUserId",
                        column: x => x.CounterUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyCounts_Users_RecordedByUserId",
                        column: x => x.RecordedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplyCountLines",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplyCountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplyItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ItemSku = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ItemMeasure = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ItemPlace = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SystemStock = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    Counted = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SupplyMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplyCountLines", x => x.Id);
                    table.CheckConstraint("CK_SupplyCountLines_Adjustment", "([Counted] = [SystemStock] AND [SupplyMovementId] IS NULL) OR ([Counted] <> [SystemStock] AND [SupplyMovementId] IS NOT NULL)");
                    table.CheckConstraint("CK_SupplyCountLines_Amounts", "[SystemStock] >= 0 AND [Counted] >= 0 AND [Counted] <= 1000000");
                    table.ForeignKey(
                        name: "FK_SupplyCountLines_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyCountLines_SupplyCounts_SupplyCountId",
                        column: x => x.SupplyCountId,
                        principalSchema: "ops",
                        principalTable: "SupplyCounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SupplyCountLines_SupplyItems_SupplyItemId",
                        column: x => x.SupplyItemId,
                        principalSchema: "ops",
                        principalTable: "SupplyItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyCountLines_SupplyMovements_SupplyMovementId",
                        column: x => x.SupplyMovementId,
                        principalSchema: "ops",
                        principalTable: "SupplyMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCountLines_PropertyId",
                schema: "ops",
                table: "SupplyCountLines",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCountLines_SupplyCountId_SupplyItemId",
                schema: "ops",
                table: "SupplyCountLines",
                columns: new[] { "SupplyCountId", "SupplyItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCountLines_SupplyItemId",
                schema: "ops",
                table: "SupplyCountLines",
                column: "SupplyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCountLines_SupplyMovementId",
                schema: "ops",
                table: "SupplyCountLines",
                column: "SupplyMovementId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCounts_CounterUserId",
                schema: "ops",
                table: "SupplyCounts",
                column: "CounterUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCounts_PropertyId_Code",
                schema: "ops",
                table: "SupplyCounts",
                columns: new[] { "PropertyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCounts_PropertyId_CommandId",
                schema: "ops",
                table: "SupplyCounts",
                columns: new[] { "PropertyId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCounts_PropertyId_CreatedAtUtc",
                schema: "ops",
                table: "SupplyCounts",
                columns: new[] { "PropertyId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplyCounts_RecordedByUserId",
                schema: "ops",
                table: "SupplyCounts",
                column: "RecordedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplyCountLines",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "SupplyCounts",
                schema: "ops");
        }
    }
}
