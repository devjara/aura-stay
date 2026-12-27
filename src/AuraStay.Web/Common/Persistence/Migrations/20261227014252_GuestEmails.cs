using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GuestEmails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DedupKey",
                schema: "notify",
                table: "EmailMessages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LanguageCode",
                schema: "core",
                table: "Bookings",
                type: "nchar(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GuestEmailRules",
                schema: "notify",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    EnabledSinceUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    DaysBefore = table.Column<int>(type: "int", nullable: true),
                    ShowSteps = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestEmailRules", x => new { x.PropertyId, x.Kind });
                    table.CheckConstraint("CK_GuestEmailRules_DaysBefore", "[DaysBefore] IS NULL OR [DaysBefore] BETWEEN 1 AND 30");
                    table.ForeignKey(
                        name: "FK_GuestEmailRules_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmailMessages_DedupKey",
                schema: "notify",
                table: "EmailMessages",
                column: "DedupKey",
                unique: true,
                filter: "[DedupKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuestEmailRules",
                schema: "notify");

            migrationBuilder.DropIndex(
                name: "IX_EmailMessages_DedupKey",
                schema: "notify",
                table: "EmailMessages");

            migrationBuilder.DropColumn(
                name: "DedupKey",
                schema: "notify",
                table: "EmailMessages");

            migrationBuilder.DropColumn(
                name: "LanguageCode",
                schema: "core",
                table: "Bookings");
        }
    }
}
