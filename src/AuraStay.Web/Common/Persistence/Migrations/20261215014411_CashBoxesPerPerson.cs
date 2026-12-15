using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CashBoxesPerPerson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CashShifts_OneOpen",
                schema: "ops",
                table: "CashShifts");

            migrationBuilder.AddColumn<decimal>(
                name: "CashFloat",
                schema: "auth",
                table: "Users",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscrepancyLimit",
                schema: "ops",
                table: "CashCuts",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsFlagged",
                schema: "ops",
                table: "CashCuts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                schema: "ops",
                table: "CashCuts",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAtUtc",
                schema: "ops",
                table: "CashCuts",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedByName",
                schema: "ops",
                table: "CashCuts",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                schema: "ops",
                table: "CashCuts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PropertyCashSettings",
                schema: "ops",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DiscrepancyLimit = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    OutflowLimit = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    DefaultFloat = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyCashSettings", x => x.PropertyId);
                    table.CheckConstraint("CK_PropertyCashSettings_Amounts", "[DiscrepancyLimit] >= 0 AND [OutflowLimit] >= 0 AND [DefaultFloat] >= 0");
                    table.ForeignKey(
                        name: "FK_PropertyCashSettings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_CashShifts_OneOpen",
                schema: "ops",
                table: "CashShifts",
                columns: new[] { "PropertyId", "OpenedByUserId" },
                unique: true,
                filter: "[Status] = 'open'");

            migrationBuilder.CreateIndex(
                name: "IX_CashCuts_PropertyId_IsFlagged",
                schema: "ops",
                table: "CashCuts",
                columns: new[] { "PropertyId", "IsFlagged" },
                filter: "[IsFlagged] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PropertyCashSettings",
                schema: "ops");

            migrationBuilder.DropIndex(
                name: "UX_CashShifts_OneOpen",
                schema: "ops",
                table: "CashShifts");

            migrationBuilder.DropIndex(
                name: "IX_CashCuts_PropertyId_IsFlagged",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "CashFloat",
                schema: "auth",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "DiscrepancyLimit",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "IsFlagged",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "ReviewedAtUtc",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "ReviewedByName",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                schema: "ops",
                table: "CashCuts");

            migrationBuilder.CreateIndex(
                name: "UX_CashShifts_OneOpen",
                schema: "ops",
                table: "CashShifts",
                column: "PropertyId",
                unique: true,
                filter: "[Status] = 'open'");
        }
    }
}
