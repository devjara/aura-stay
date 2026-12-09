using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CmsContentModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CmsSections",
                schema: "cms");

            migrationBuilder.DropColumn(
                name: "MimeType",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Url",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.AlterColumn<int>(
                name: "SizeBytes",
                schema: "cms",
                table: "MediaAssets",
                type: "int",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<byte[]>(
                name: "Content",
                schema: "cms",
                table: "MediaAssets",
                type: "varbinary(max)",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                schema: "cms",
                table: "MediaAssets",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Height",
                schema: "cms",
                table: "MediaAssets",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Width",
                schema: "cms",
                table: "MediaAssets",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "Pages",
                schema: "cms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PageKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pages_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Blocks",
                schema: "cms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlockKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    BlockType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Blocks_Pages_PageId",
                        column: x => x.PageId,
                        principalSchema: "cms",
                        principalTable: "Pages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BlockContents",
                schema: "cms",
                columns: table => new
                {
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LanguageCode = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    DraftJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PublishedJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockContents", x => new { x.BlockId, x.LanguageCode });
                    table.CheckConstraint("CK_BlockContents_Draft", "ISJSON([DraftJson]) = 1");
                    table.CheckConstraint("CK_BlockContents_Published", "[PublishedJson] IS NULL OR ISJSON([PublishedJson]) = 1");
                    table.CheckConstraint("CK_BlockContents_Schema", "[SchemaVersion] >= 1");
                    table.ForeignKey(
                        name: "FK_BlockContents_Blocks_BlockId",
                        column: x => x.BlockId,
                        principalSchema: "cms",
                        principalTable: "Blocks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BlockContents_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BlockReferences",
                schema: "cms",
                columns: table => new
                {
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LanguageCode = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    RefKind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RefId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockReferences", x => new { x.BlockId, x.LanguageCode, x.RefKind, x.RefId });
                    table.CheckConstraint("CK_BlockReferences_Kind", "[RefKind] IN ('media', 'unit', 'addon')");
                    table.ForeignKey(
                        name: "FK_BlockReferences_BlockContents_BlockId_LanguageCode",
                        columns: x => new { x.BlockId, x.LanguageCode },
                        principalSchema: "cms",
                        principalTable: "BlockContents",
                        principalColumns: new[] { "BlockId", "LanguageCode" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAssets_ContentType",
                schema: "cms",
                table: "MediaAssets",
                sql: "[ContentType] IN ('image/png', 'image/jpeg', 'image/webp')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAssets_Dimensions",
                schema: "cms",
                table: "MediaAssets",
                sql: "[Width] > 0 AND [Height] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MediaAssets_Size",
                schema: "cms",
                table: "MediaAssets",
                sql: "[SizeBytes] > 0 AND [SizeBytes] <= 4194304");

            migrationBuilder.CreateIndex(
                name: "IX_BlockContents_UpdatedByUserId",
                schema: "cms",
                table: "BlockContents",
                column: "UpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_BlockReferences_RefKind_RefId",
                schema: "cms",
                table: "BlockReferences",
                columns: new[] { "RefKind", "RefId" });

            migrationBuilder.CreateIndex(
                name: "IX_Blocks_PageId_BlockKey",
                schema: "cms",
                table: "Blocks",
                columns: new[] { "PageId", "BlockKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pages_PropertyId_PageKey",
                schema: "cms",
                table: "Pages",
                columns: new[] { "PropertyId", "PageKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlockReferences",
                schema: "cms");

            migrationBuilder.DropTable(
                name: "BlockContents",
                schema: "cms");

            migrationBuilder.DropTable(
                name: "Blocks",
                schema: "cms");

            migrationBuilder.DropTable(
                name: "Pages",
                schema: "cms");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MediaAssets_ContentType",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MediaAssets_Dimensions",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MediaAssets_Size",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Content",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "ContentType",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Height",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.DropColumn(
                name: "Width",
                schema: "cms",
                table: "MediaAssets");

            migrationBuilder.AlterColumn<long>(
                name: "SizeBytes",
                schema: "cms",
                table: "MediaAssets",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "MimeType",
                schema: "cms",
                table: "MediaAssets",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Url",
                schema: "cms",
                table: "MediaAssets",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "CmsSections",
                schema: "cms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsPublished = table.Column<bool>(type: "bit", nullable: false),
                    LanguageCode = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    PageSlug = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SectionKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CmsSections", x => x.Id);
                    table.CheckConstraint("CK_CmsSections_Json", "ISJSON([ContentJson]) = 1");
                    table.ForeignKey(
                        name: "FK_CmsSections_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CmsSections_PropertyId_PageSlug_SectionKey_LanguageCode",
                schema: "cms",
                table: "CmsSections",
                columns: new[] { "PropertyId", "PageSlug", "SectionKey", "LanguageCode" },
                unique: true);
        }
    }
}
