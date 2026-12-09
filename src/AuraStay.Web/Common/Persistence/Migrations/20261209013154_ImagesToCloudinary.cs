using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImagesToCloudinary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Content",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                schema: "core",
                table: "PropertyLogos",
                type: "varbinary(max)",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)");

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                schema: "core",
                table: "PropertyLogos",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Version",
                schema: "core",
                table: "PropertyLogos",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                schema: "cms",
                table: "MediaAssets",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<long>(
                name: "Version",
                schema: "cms",
                table: "MediaAssets",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "ops",
                table: "LostItemPhotos",
                type: "varbinary(max)",
                nullable: true,
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)");

            migrationBuilder.AddColumn<string>(
                name: "PublicId",
                schema: "ops",
                table: "LostItemPhotos",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PropertyLogos_Stored",
                schema: "core",
                table: "PropertyLogos",
                sql: "[Content] IS NOT NULL OR [PublicId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LostItemPhotos_Stored",
                schema: "ops",
                table: "LostItemPhotos",
                sql: "[Data] IS NOT NULL OR [PublicId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PropertyLogos_Stored",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LostItemPhotos_Stored",
                schema: "ops",
                table: "LostItemPhotos");

            migrationBuilder.DropColumn(
                name: "PublicId",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "core",
                table: "PropertyLogos");

            migrationBuilder.DropColumn(
                name: "PublicId",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "PublicId",
                schema: "ops",
                table: "LostItemPhotos");

            migrationBuilder.AlterColumn<byte[]>(
                name: "Content",
                schema: "core",
                table: "PropertyLogos",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                schema: "cms",
                table: "MediaAssets",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AlterColumn<byte[]>(
                name: "Data",
                schema: "ops",
                table: "LostItemPhotos",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: new byte[0],
                oldClrType: typeof(byte[]),
                oldType: "varbinary(max)",
                oldNullable: true);
        }
    }
}
