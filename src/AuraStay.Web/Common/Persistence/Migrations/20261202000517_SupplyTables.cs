using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplyTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplyItems",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Measure = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Place = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Stock = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    Minimum = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Supplier = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplyItems", x => x.Id);
                    table.CheckConstraint("CK_SupplyItems_Minimum", "[Minimum] >= 0 AND [Minimum] <= 1000000");
                    table.CheckConstraint("CK_SupplyItems_Stock", "[Stock] >= 0 AND [Stock] <= 1000000");
                    table.CheckConstraint("CK_SupplyItems_UnitCost", "[UnitCost] IS NULL OR ([UnitCost] >= 0 AND [UnitCost] <= 1000000)");
                    table.ForeignKey(
                        name: "FK_SupplyItems_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupplyMovements",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplyItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    Before = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    After = table.Column<decimal>(type: "decimal(12,3)", precision: 12, scale: 3, nullable: false),
                    Area = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    StaffUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StaffName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ItemName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ItemSku = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ItemCategory = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ItemMeasure = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    PurchaseUnitCost = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    PreviousUnitCost = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Payment = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplyMovements", x => x.Id);
                    table.CheckConstraint("CK_SupplyMovements_Balance", "[Before] >= 0 AND [After] >= 0 AND [After] <= 1000000");
                    table.CheckConstraint("CK_SupplyMovements_Direction", "([Type] = 'entry' AND [After] > [Before]) OR ([Type] = 'exit' AND [After] < [Before]) OR ([Type] = 'count' AND [After] <> [Before])");
                    table.CheckConstraint("CK_SupplyMovements_Purchase", "([Payment] IS NULL AND [PurchaseUnitCost] IS NULL AND [PreviousUnitCost] IS NULL) OR ([Payment] IS NOT NULL AND [Type] = 'entry' AND [PurchaseUnitCost] >= 0 AND [PurchaseUnitCost] <= 1000000 AND ([Payment] <> 'courtesy' OR [PurchaseUnitCost] = 0))");
                    table.CheckConstraint("CK_SupplyMovements_Unit", "[UnitId] IS NULL OR ([Type] = 'exit' AND [Area] = 'units')");
                    table.ForeignKey(
                        name: "FK_SupplyMovements_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyMovements_SupplyItems_SupplyItemId",
                        column: x => x.SupplyItemId,
                        principalSchema: "ops",
                        principalTable: "SupplyItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyMovements_Units_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "core",
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SupplyMovements_Users_StaffUserId",
                        column: x => x.StaffUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplyItems_PropertyId_Sku",
                schema: "ops",
                table: "SupplyItems",
                columns: new[] { "PropertyId", "Sku" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplyMovements_PropertyId_AtUtc",
                schema: "ops",
                table: "SupplyMovements",
                columns: new[] { "PropertyId", "AtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplyMovements_StaffUserId",
                schema: "ops",
                table: "SupplyMovements",
                column: "StaffUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyMovements_SupplyItemId",
                schema: "ops",
                table: "SupplyMovements",
                column: "SupplyItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyMovements_UnitId",
                schema: "ops",
                table: "SupplyMovements",
                column: "UnitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplyMovements",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "SupplyItems",
                schema: "ops");
        }
    }
}
