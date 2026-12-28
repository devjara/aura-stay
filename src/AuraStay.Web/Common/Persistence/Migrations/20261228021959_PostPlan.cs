using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PostPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Details",
                schema: "core",
                table: "LocalEvents",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Place",
                schema: "core",
                table: "LocalEvents",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                schema: "core",
                table: "LocalEvents",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PostPlanMarks",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SeasonName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SeasonStart = table.Column<DateOnly>(type: "date", nullable: false),
                    Step = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    DoneByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoneAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PostPlanMarks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PostPlanMarks_LocalEvents_LocalEventId",
                        column: x => x.LocalEventId,
                        principalSchema: "core",
                        principalTable: "LocalEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PostPlanMarks_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PostPlanMarks_Users_DoneByUserId",
                        column: x => x.DoneByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PostPlanMarks_DoneByUserId",
                schema: "core",
                table: "PostPlanMarks",
                column: "DoneByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PostPlanMarks_LocalEventId",
                schema: "core",
                table: "PostPlanMarks",
                column: "LocalEventId");

            migrationBuilder.CreateIndex(
                name: "IX_PostPlanMarks_PropertyId_SeasonStart_SeasonName_Step",
                schema: "core",
                table: "PostPlanMarks",
                columns: new[] { "PropertyId", "SeasonStart", "SeasonName", "Step" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PostPlanMarks",
                schema: "core");

            migrationBuilder.DropColumn(
                name: "Details",
                schema: "core",
                table: "LocalEvents");

            migrationBuilder.DropColumn(
                name: "Place",
                schema: "core",
                table: "LocalEvents");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                schema: "core",
                table: "LocalEvents");
        }
    }
}
