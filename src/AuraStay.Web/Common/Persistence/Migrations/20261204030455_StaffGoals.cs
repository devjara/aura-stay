using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffGoals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TeamArea",
                schema: "auth",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StaffGoalNotes",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffGoalNotes", x => x.Id);
                    table.CheckConstraint("CK_StaffGoalNotes_Month", "DAY([Month]) = 1");
                    table.ForeignKey(
                        name: "FK_StaffGoalNotes_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffGoalNotes_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffGoalNotes_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffGoals",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Origin = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    MetricKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Rule = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Target = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Actual = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Quarterly = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffGoals", x => x.Id);
                    table.CheckConstraint("CK_StaffGoals_Amounts", "[Target] >= 0 AND [Target] <= 100000000 AND [Actual] >= 0 AND [Actual] <= 100000000");
                    table.CheckConstraint("CK_StaffGoals_Origin", "([Origin] = N'catalog' AND [MetricKey] IS NOT NULL) OR ([Origin] = N'custom' AND [MetricKey] IS NULL)");
                    table.CheckConstraint("CK_StaffGoals_Percent", "[Unit] <> N'%' OR ([Target] <= 100 AND [Actual] <= 100)");
                    table.CheckConstraint("CK_StaffGoals_Period", "[EndDate] >= [StartDate] AND DAY([StartDate]) = 1");
                    table.CheckConstraint("CK_StaffGoals_Unit", "[Unit] IN (N'%', N'$', N'#', N'Sí/No', N'min')");
                    table.ForeignKey(
                        name: "FK_StaffGoals_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffGoals_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffGoals_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StaffGoals_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoalNotes_PropertyId_UserId_Month",
                schema: "ops",
                table: "StaffGoalNotes",
                columns: new[] { "PropertyId", "UserId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoalNotes_UpdatedByUserId",
                schema: "ops",
                table: "StaffGoalNotes",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoalNotes_UserId",
                schema: "ops",
                table: "StaffGoalNotes",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoals_CreatedByUserId",
                schema: "ops",
                table: "StaffGoals",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoals_PropertyId_StartDate_EndDate",
                schema: "ops",
                table: "StaffGoals",
                columns: new[] { "PropertyId", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoals_PropertyId_UserId",
                schema: "ops",
                table: "StaffGoals",
                columns: new[] { "PropertyId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoals_UpdatedByUserId",
                schema: "ops",
                table: "StaffGoals",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffGoals_UserId",
                schema: "ops",
                table: "StaffGoals",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UX_StaffGoals_MetricStart",
                schema: "ops",
                table: "StaffGoals",
                columns: new[] { "PropertyId", "UserId", "MetricKey", "StartDate" },
                unique: true,
                filter: "[MetricKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StaffGoalNotes",
                schema: "ops");

            migrationBuilder.DropTable(
                name: "StaffGoals",
                schema: "ops");

            migrationBuilder.DropColumn(
                name: "TeamArea",
                schema: "auth",
                table: "Users");
        }
    }
}
