using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ZoneInsights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FollowedSources",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Network = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Handle = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    IsHashtag = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FollowedSources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FollowedSources_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ZonePosts",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Network = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Url = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: false),
                    Topic = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsOwn = table.Column<bool>(type: "bit", nullable: false),
                    CompetitorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZonePosts", x => x.Id);
                    table.CheckConstraint("CK_ZonePosts_Author", "[IsOwn] = 0 OR [CompetitorId] IS NULL");
                    table.ForeignKey(
                        name: "FK_ZonePosts_Competitors_CompetitorId",
                        column: x => x.CompetitorId,
                        principalSchema: "core",
                        principalTable: "Competitors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ZonePosts_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FollowedSources_PropertyId_Network_IsHashtag_Handle",
                schema: "core",
                table: "FollowedSources",
                columns: new[] { "PropertyId", "Network", "IsHashtag", "Handle" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ZonePosts_CompetitorId",
                schema: "core",
                table: "ZonePosts",
                column: "CompetitorId");

            migrationBuilder.CreateIndex(
                name: "IX_ZonePosts_PropertyId_PostedOn",
                schema: "core",
                table: "ZonePosts",
                columns: new[] { "PropertyId", "PostedOn" });

            migrationBuilder.CreateIndex(
                name: "IX_ZonePosts_PropertyId_Url",
                schema: "core",
                table: "ZonePosts",
                columns: new[] { "PropertyId", "Url" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FollowedSources",
                schema: "core");

            migrationBuilder.DropTable(
                name: "ZonePosts",
                schema: "core");
        }
    }
}
