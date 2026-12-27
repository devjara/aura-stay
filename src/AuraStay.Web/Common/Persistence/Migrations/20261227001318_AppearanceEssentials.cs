using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppearanceEssentials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MenuPhrase",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PortalPhones",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PortalQuickMessages",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "WifiName",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "WifiPassword",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(63)",
                maxLength: 63,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                EXEC(N'UPDATE core.PropertyBrandSettings SET
                    MenuPhrase = N''Una buena mesa. Un momento para disfrutar.'',
                    PortalQuickMessages = N''["Toallas extra","Limpieza","Hielo / Agua","Reportar falla","Extender estancia","Pedir cuenta"]'',
                    PortalPhones = CASE WHEN PortalShowDirectory = 1 THEN N''[{"Area":"Emergencias","Number":"911"}]'' ELSE N''[]'' END');
                DELETE FROM core.PropertyLogos WHERE Variant = 'monochrome';
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyBrandSettings_Radius",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyBrandSettings_Typography",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "AutoMonochrome",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "LoginShowSignature",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "PortalNeutralBubbles",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "PortalShowDirectory",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "QrShowLogo",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "QrUseBrandColor",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "Radius",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "TicketPrintLogo",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "Typography",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos",
                sql: "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropColumn(
                name: "MenuPhrase",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "PortalPhones",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "PortalQuickMessages",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "WifiName",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.DropColumn(
                name: "WifiPassword",
                schema: "core",
                table: "PropertyBrandSettings");

            migrationBuilder.AddColumn<bool>(
                name: "AutoMonochrome",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "LoginShowSignature",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "PortalNeutralBubbles",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PortalShowDirectory",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "QrShowLogo",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "QrUseBrandColor",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<byte>(
                name: "Radius",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)8);

            migrationBuilder.AddColumn<bool>(
                name: "TicketPrintLogo",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Typography",
                schema: "core",
                table: "PropertyBrandSettings",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: false,
                defaultValue: "modern");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_ContentType",
                schema: "core",
                table: "PropertyLogos",
                sql: "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp') AND ([Variant] <> 'monochrome' OR [ContentType] = 'image/png')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyBrandSettings_Radius",
                schema: "core",
                table: "PropertyBrandSettings",
                sql: "[Radius] IN (2, 8, 14)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyBrandSettings_Typography",
                schema: "core",
                table: "PropertyBrandSettings",
                sql: "[Typography] IN ('modern', 'editorial', 'geometric')");
        }
    }
}
