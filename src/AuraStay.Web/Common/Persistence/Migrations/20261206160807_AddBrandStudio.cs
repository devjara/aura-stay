using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBrandStudio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_Size",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.CreateTable(
                name: "PropertyBrandSettings",
                schema: "core",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Radius = table.Column<byte>(type: "tinyint", nullable: false),
                    Typography = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    LoginCover = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    LoginTitle = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    LoginSubtitle = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                    LoginShowSignature = table.Column<bool>(type: "bit", nullable: false),
                    PortalWelcome = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    PortalNeutralBubbles = table.Column<bool>(type: "bit", nullable: false),
                    PortalShowDirectory = table.Column<bool>(type: "bit", nullable: false),
                    TicketBusinessName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TicketContact = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: false),
                    TicketFooter = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    TicketPrintLogo = table.Column<bool>(type: "bit", nullable: false),
                    TicketWidthMm = table.Column<byte>(type: "tinyint", nullable: false),
                    AutoMonochrome = table.Column<bool>(type: "bit", nullable: false),
                    QrUseBrandColor = table.Column<bool>(type: "bit", nullable: false),
                    QrShowLogo = table.Column<bool>(type: "bit", nullable: false),
                    QrFrameText = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyBrandSettings", x => x.PropertyId);
                    table.CheckConstraint("CK_PropertyBrandSettings_LoginCover", "[LoginCover] IN ('resort', 'forest', 'boutique', 'custom')");
                    table.CheckConstraint("CK_PropertyBrandSettings_Radius", "[Radius] IN (2, 8, 14)");
                    table.CheckConstraint("CK_PropertyBrandSettings_TicketWidth", "[TicketWidthMm] IN (58, 80)");
                    table.CheckConstraint("CK_PropertyBrandSettings_Typography", "[Typography] IN ('modern', 'editorial', 'geometric')");
                    table.ForeignKey(
                        name: "FK_PropertyBrandSettings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropertyBrandSettings_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos",
                sql: "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp') AND ([Variant] <> 'monochrome' OR [ContentType] = 'image/png')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_Size",
                schema: "core",
                table: "PropertyLogos",
                sql: "[SizeBytes] > 0 AND ([SizeBytes] <= 1048576 OR ([Variant] = 'cover' AND [SizeBytes] <= 4194304))");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyBrandSettings_UpdatedByUserId",
                schema: "core",
                table: "PropertyBrandSettings",
                column: "UpdatedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PropertyBrandSettings",
                schema: "core");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_Size",
                schema: "core",
                table: "PropertyLogos");

            // Las dos formas nuevas no caben en los CHECK de antes (la portada
            // pasa de 1 MB): sin borrarlas, deshacer la migración fallaría.
            migrationBuilder.Sql("DELETE FROM [core].[PropertyLogos] WHERE [Variant] IN ('monochrome', 'cover');");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos",
                sql: "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_Size",
                schema: "core",
                table: "PropertyLogos",
                sql: "[SizeBytes] > 0 AND [SizeBytes] <= 1048576");
        }
    }
}
