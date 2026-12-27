using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PriceOpportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MaxPrice",
                schema: "core",
                table: "Units",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MinPrice",
                schema: "core",
                table: "Units",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Competitors",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    WeekendPrice = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PriceSeenAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Competitors", x => x.Id);
                    table.CheckConstraint("CK_Competitors_Price", "[WeekendPrice] > 0");
                    table.ForeignKey(
                        name: "FK_Competitors_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LocalEvents",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ThroughDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Demand = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalEvents", x => x.Id);
                    table.CheckConstraint("CK_LocalEvents_Span", "[ThroughDate] >= [StartDate]");
                    table.ForeignKey(
                        name: "FK_LocalEvents_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PriceDecisions",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PreviousAmount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PricePerNight = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false),
                    RateRuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecidedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceDecisions", x => x.Id);
                    table.CheckConstraint("CK_PriceDecisions_Price", "[PricePerNight] > 0 AND [PreviousAmount] >= 0");
                    table.CheckConstraint("CK_PriceDecisions_Span", "[EndDate] > [StartDate]");
                    table.ForeignKey(
                        name: "FK_PriceDecisions_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PriceDecisions_Units_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "core",
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PriceDecisions_Users_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Units_PriceLimits",
                schema: "core",
                table: "Units",
                sql: "([MinPrice] IS NULL OR [MinPrice] > 0) AND ([MaxPrice] IS NULL OR [MaxPrice] > 0) AND ([MinPrice] IS NULL OR [MaxPrice] IS NULL OR [MinPrice] <= [MaxPrice])");

            migrationBuilder.CreateIndex(
                name: "IX_Competitors_PropertyId",
                schema: "core",
                table: "Competitors",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_LocalEvents_PropertyId_StartDate",
                schema: "core",
                table: "LocalEvents",
                columns: new[] { "PropertyId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceDecisions_DecidedByUserId",
                schema: "core",
                table: "PriceDecisions",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceDecisions_PropertyId_EndDate",
                schema: "core",
                table: "PriceDecisions",
                columns: new[] { "PropertyId", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_PriceDecisions_UnitId",
                schema: "core",
                table: "PriceDecisions",
                column: "UnitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Competitors",
                schema: "core");

            migrationBuilder.DropTable(
                name: "LocalEvents",
                schema: "core");

            migrationBuilder.DropTable(
                name: "PriceDecisions",
                schema: "core");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Units_PriceLimits",
                schema: "core",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "MaxPrice",
                schema: "core",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "MinPrice",
                schema: "core",
                table: "Units");
        }
    }
}
