using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPropertyBranding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BrandColor",
                schema: "core",
                table: "Properties",
                type: "nchar(7)",
                fixedLength: true,
                maxLength: 7,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PropertyLogos",
                schema: "core",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Variant = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropertyLogos", x => new { x.PropertyId, x.Variant });
                    table.CheckConstraint("CK_PropertyLogos_ContentType", "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");
                    table.CheckConstraint("CK_PropertyLogos_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 1048576");
                    table.ForeignKey(
                        name: "FK_PropertyLogos_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PropertyLogos_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Properties_BrandColor",
                schema: "core",
                table: "Properties",
                sql: "[BrandColor] IS NULL OR [BrandColor] COLLATE Latin1_General_BIN2 LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]'");

            migrationBuilder.CreateIndex(
                name: "IX_PropertyLogos_UploadedByUserId",
                schema: "core",
                table: "PropertyLogos",
                column: "UploadedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PropertyLogos",
                schema: "core");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Properties_BrandColor",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "BrandColor",
                schema: "core",
                table: "Properties");
        }
    }
}
