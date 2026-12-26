using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Units_UnitCategories_UnitCategoryId",
                schema: "core",
                table: "Units");

            migrationBuilder.CreateTable(
                name: "Categories",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Catalog = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Tone = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    DoorStyle = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Categories_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Subcategories",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Subcategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Subcategories_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "core",
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Subcategories_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_PropertyId_Catalog_Name",
                schema: "core",
                table: "Categories",
                columns: new[] { "PropertyId", "Catalog", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subcategories_CategoryId_Name",
                schema: "core",
                table: "Subcategories",
                columns: new[] { "CategoryId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Subcategories_PropertyId",
                schema: "core",
                table: "Subcategories",
                column: "PropertyId");

            migrationBuilder.Sql("""
                EXEC(N'
                WITH Kept AS (
                    SELECT c.Id, c.PropertyId, c.Name, c.SortOrder, c.DoorStyle,
                        ROW_NUMBER() OVER (PARTITION BY c.PropertyId ORDER BY c.SortOrder, c.Name, c.Id) AS Position,
                        ROW_NUMBER() OVER (PARTITION BY c.PropertyId, c.Name ORDER BY c.SortOrder, c.Id) AS Repeated
                    FROM core.UnitCategories c
                    WHERE c.IsDeleted = 0 OR EXISTS (SELECT 1 FROM core.Units u WHERE u.UnitCategoryId = c.Id)
                )
                INSERT INTO core.Categories (Id, PropertyId, Catalog, Name, Tone, SortOrder, DoorStyle)
                SELECT Id, PropertyId, N''units'',
                    CASE WHEN Repeated = 1 THEN Name ELSE CONCAT(LEFT(Name, 74), N'' ('', Repeated, N'')'') END,
                    CHOOSE((Position - 1) % 6 + 1, N''blue'', N''green'', N''peach'', N''lilac'', N''sand'', N''pink''),
                    Position * 10, DoorStyle
                FROM Kept
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                INSERT INTO core.Categories (Id, PropertyId, Catalog, Name, Tone, SortOrder)
                SELECT NEWID(), p.Id, v.Catalog, v.Name, v.Tone, v.SortOrder
                FROM core.Properties p
                CROSS JOIN (VALUES
                    (N''dishes'', N''Desayunos'', N''sand'', 10),
                    (N''dishes'', N''Entradas'', N''green'', 20),
                    (N''dishes'', N''Platos fuertes'', N''blue'', 30),
                    (N''dishes'', N''Brasas'', N''peach'', 40),
                    (N''dishes'', N''Postres'', N''pink'', 50),
                    (N''dishes'', N''Bebidas y mixología'', N''lilac'', 60),
                    (N''services'', N''Spa y bienestar'', N''lilac'', 10),
                    (N''services'', N''Asistencia al huésped'', N''green'', 20),
                    (N''services'', N''Mantenimiento'', N''peach'', 30),
                    (N''supplies'', N''Alimentos y bebidas'', N''peach'', 10),
                    (N''supplies'', N''Limpieza y amenidades'', N''blue'', 20),
                    (N''supplies'', N''Blancos y lencería'', N''lilac'', 30),
                    (N''supplies'', N''Mantenimiento y general'', N''sand'', 40),
                    (N''lost_items'', N''Electrónica'', N''blue'', 10),
                    (N''lost_items'', N''Documentos / Valor'', N''peach'', 20),
                    (N''lost_items'', N''Ropa y Accesorios'', N''lilac'', 30),
                    (N''lost_items'', N''Joyería'', N''sand'', 40),
                    (N''lost_items'', N''Otros'', N''green'', 50)) v (Catalog, Name, Tone, SortOrder)
                ')
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "SupplyItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "LostItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "restaurant",
                table: "Dishes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubcategoryId",
                schema: "core",
                table: "Units",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ItemCategory",
                schema: "ops",
                table: "SupplyMovements",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "ItemCategoryTone",
                schema: "ops",
                table: "SupplyMovements",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SubcategoryId",
                schema: "ops",
                table: "SupplyItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<string>(
                name: "CategoryTone",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubcategoryId",
                schema: "ops",
                table: "LostItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SubcategoryId",
                schema: "restaurant",
                table: "Dishes",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET CategoryId = c.Id
                FROM restaurant.Dishes i
                JOIN (VALUES
                    (N''breakfast'', N''Desayunos''),
                    (N''starters'', N''Entradas''),
                    (N''main_courses'', N''Platos fuertes''),
                    (N''grill'', N''Brasas''),
                    (N''desserts'', N''Postres''),
                    (N''drinks'', N''Bebidas y mixología'')) v (Code, Name) ON v.Code = i.Category
                JOIN core.Categories c ON c.PropertyId = i.PropertyId AND c.Catalog = N''dishes'' AND c.Name = v.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET CategoryId = c.Id
                FROM ops.ServiceCatalogItems i
                JOIN (VALUES
                    (N''spa'', N''Spa y bienestar''),
                    (N''assistance'', N''Asistencia al huésped''),
                    (N''maintenance'', N''Mantenimiento'')) v (Code, Name) ON v.Code = i.Category
                JOIN core.Categories c ON c.PropertyId = i.PropertyId AND c.Catalog = N''services'' AND c.Name = v.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET CategoryId = c.Id
                FROM ops.SupplyItems i
                JOIN (VALUES
                    (N''food'', N''Alimentos y bebidas''),
                    (N''cleaning'', N''Limpieza y amenidades''),
                    (N''linen'', N''Blancos y lencería''),
                    (N''maintenance'', N''Mantenimiento y general'')) v (Code, Name) ON v.Code = i.Category
                JOIN core.Categories c ON c.PropertyId = i.PropertyId AND c.Catalog = N''supplies'' AND c.Name = v.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET CategoryId = c.Id
                FROM ops.LostItems i
                JOIN (VALUES
                    (N''electronics'', N''Electrónica''),
                    (N''documents'', N''Documentos / Valor''),
                    (N''clothing'', N''Ropa y Accesorios''),
                    (N''jewelry'', N''Joyería''),
                    (N''other'', N''Otros'')) v (Code, Name) ON v.Code = i.Category
                JOIN core.Categories c ON c.PropertyId = i.PropertyId AND c.Catalog = N''lost_items'' AND c.Name = v.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET ItemCategory = v.Name, ItemCategoryTone = v.Tone
                FROM ops.SupplyMovements i
                JOIN (VALUES
                    (N''food'', N''Alimentos y bebidas'', N''peach''),
                    (N''cleaning'', N''Limpieza y amenidades'', N''blue''),
                    (N''linen'', N''Blancos y lencería'', N''lilac''),
                    (N''maintenance'', N''Mantenimiento y general'', N''sand'')) v (Code, Name, Tone) ON v.Code = i.ItemCategory
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = v.Name, CategoryTone = v.Tone
                FROM ops.ServiceOrderLines i
                JOIN (VALUES
                    (N''food'', N''Alimentos'', N''peach''),
                    (N''spa'', N''Spa y bienestar'', N''lilac''),
                    (N''assistance'', N''Asistencia al huésped'', N''green''),
                    (N''maintenance'', N''Mantenimiento'', N''peach'')) v (Code, Name, Tone) ON v.Code = i.Category
                ')
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "SupplyItems",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                schema: "ops",
                table: "LostItems",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                schema: "restaurant",
                table: "Dishes",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.DropCheckConstraint(
                name: "CK_ServiceCatalogItems_Category",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropColumn(
                name: "Category",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.CreateIndex(
                name: "IX_Units_SubcategoryId",
                schema: "core",
                table: "Units",
                column: "SubcategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyItems_CategoryId",
                schema: "ops",
                table: "SupplyItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplyItems_SubcategoryId",
                schema: "ops",
                table: "SupplyItems",
                column: "SubcategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCatalogItems_CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCatalogItems_SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "SubcategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_CategoryId",
                schema: "ops",
                table: "LostItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_LostItems_SubcategoryId",
                schema: "ops",
                table: "LostItems",
                column: "SubcategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Dishes_CategoryId",
                schema: "restaurant",
                table: "Dishes",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Dishes_SubcategoryId",
                schema: "restaurant",
                table: "Dishes",
                column: "SubcategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Dishes_Categories_CategoryId",
                schema: "restaurant",
                table: "Dishes",
                column: "CategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Dishes_Subcategories_SubcategoryId",
                schema: "restaurant",
                table: "Dishes",
                column: "SubcategoryId",
                principalSchema: "core",
                principalTable: "Subcategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_LostItems_Categories_CategoryId",
                schema: "ops",
                table: "LostItems",
                column: "CategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LostItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "LostItems",
                column: "SubcategoryId",
                principalSchema: "core",
                principalTable: "Subcategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCatalogItems_Categories_CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "CategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCatalogItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "SubcategoryId",
                principalSchema: "core",
                principalTable: "Subcategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplyItems_Categories_CategoryId",
                schema: "ops",
                table: "SupplyItems",
                column: "CategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupplyItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "SupplyItems",
                column: "SubcategoryId",
                principalSchema: "core",
                principalTable: "Subcategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Units_Categories_UnitCategoryId",
                schema: "core",
                table: "Units",
                column: "UnitCategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Units_Subcategories_SubcategoryId",
                schema: "core",
                table: "Units",
                column: "SubcategoryId",
                principalSchema: "core",
                principalTable: "Subcategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.DropTable(
                name: "UnitCategories",
                schema: "core");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dishes_Categories_CategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropForeignKey(
                name: "FK_Dishes_Subcategories_SubcategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropForeignKey(
                name: "FK_LostItems_Categories_CategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropForeignKey(
                name: "FK_LostItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCatalogItems_Categories_CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCatalogItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplyItems_Categories_CategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropForeignKey(
                name: "FK_SupplyItems_Subcategories_SubcategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Units_Categories_UnitCategoryId",
                schema: "core",
                table: "Units");

            migrationBuilder.DropForeignKey(
                name: "FK_Units_Subcategories_SubcategoryId",
                schema: "core",
                table: "Units");

            migrationBuilder.CreateTable(
                name: "UnitCategories",
                schema: "core",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DoorStyle = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitCategories_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UnitCategories_PropertyId_SortOrder",
                schema: "core",
                table: "UnitCategories",
                columns: new[] { "PropertyId", "SortOrder" });

            migrationBuilder.Sql("""
                EXEC(N'
                INSERT INTO core.UnitCategories (Id, PropertyId, Name, SortOrder, DoorStyle, IsDeleted)
                SELECT Id, PropertyId, Name, SortOrder, DoorStyle, 0 FROM core.Categories WHERE Catalog = N''units''
                ')
                """);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "ops",
                table: "SupplyItems",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "ops",
                table: "LostItems",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                schema: "restaurant",
                table: "Dishes",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = COALESCE(v.Code, N''main_courses'')
                FROM restaurant.Dishes i
                JOIN core.Categories c ON c.Id = i.CategoryId
                LEFT JOIN (VALUES
                    (N''breakfast'', N''Desayunos''),
                    (N''starters'', N''Entradas''),
                    (N''main_courses'', N''Platos fuertes''),
                    (N''grill'', N''Brasas''),
                    (N''desserts'', N''Postres''),
                    (N''drinks'', N''Bebidas y mixología'')) v (Code, Name) ON v.Name = c.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = COALESCE(v.Code, N''assistance'')
                FROM ops.ServiceCatalogItems i
                JOIN core.Categories c ON c.Id = i.CategoryId
                LEFT JOIN (VALUES
                    (N''spa'', N''Spa y bienestar''),
                    (N''assistance'', N''Asistencia al huésped''),
                    (N''maintenance'', N''Mantenimiento'')) v (Code, Name) ON v.Name = c.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = COALESCE(v.Code, N''maintenance'')
                FROM ops.SupplyItems i
                JOIN core.Categories c ON c.Id = i.CategoryId
                LEFT JOIN (VALUES
                    (N''food'', N''Alimentos y bebidas''),
                    (N''cleaning'', N''Limpieza y amenidades''),
                    (N''linen'', N''Blancos y lencería''),
                    (N''maintenance'', N''Mantenimiento y general'')) v (Code, Name) ON v.Name = c.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = COALESCE(v.Code, N''other'')
                FROM ops.LostItems i
                JOIN core.Categories c ON c.Id = i.CategoryId
                LEFT JOIN (VALUES
                    (N''electronics'', N''Electrónica''),
                    (N''documents'', N''Documentos / Valor''),
                    (N''clothing'', N''Ropa y Accesorios''),
                    (N''jewelry'', N''Joyería''),
                    (N''other'', N''Otros'')) v (Code, Name) ON v.Name = c.Name
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET ItemCategory = COALESCE(v.Code, N''maintenance'')
                FROM ops.SupplyMovements i
                LEFT JOIN (VALUES
                    (N''food'', N''Alimentos y bebidas''),
                    (N''cleaning'', N''Limpieza y amenidades''),
                    (N''linen'', N''Blancos y lencería''),
                    (N''maintenance'', N''Mantenimiento y general'')) v (Code, Name) ON v.Name = i.ItemCategory
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE i SET Category = COALESCE(v.Code, N''assistance'')
                FROM ops.ServiceOrderLines i
                LEFT JOIN (VALUES
                    (N''food'', N''Alimentos''),
                    (N''spa'', N''Spa y bienestar''),
                    (N''assistance'', N''Asistencia al huésped''),
                    (N''maintenance'', N''Mantenimiento'')) v (Code, Name) ON v.Name = i.Category
                ')
                """);

            migrationBuilder.AlterColumn<string>(
                name: "ItemCategory",
                schema: "ops",
                table: "SupplyMovements",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.DropIndex(
                name: "IX_Units_SubcategoryId",
                schema: "core",
                table: "Units");

            migrationBuilder.DropIndex(
                name: "IX_SupplyItems_CategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropIndex(
                name: "IX_SupplyItems_SubcategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCatalogItems_CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCatalogItems_SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropIndex(
                name: "IX_LostItems_CategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropIndex(
                name: "IX_LostItems_SubcategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropIndex(
                name: "IX_Dishes_CategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropIndex(
                name: "IX_Dishes_SubcategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropColumn(
                name: "SubcategoryId",
                schema: "core",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "ItemCategoryTone",
                schema: "ops",
                table: "SupplyMovements");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropColumn(
                name: "SubcategoryId",
                schema: "ops",
                table: "SupplyItems");

            migrationBuilder.DropColumn(
                name: "CategoryTone",
                schema: "ops",
                table: "ServiceOrderLines");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "SubcategoryId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropColumn(
                name: "SubcategoryId",
                schema: "ops",
                table: "LostItems");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropColumn(
                name: "SubcategoryId",
                schema: "restaurant",
                table: "Dishes");

            migrationBuilder.DropTable(
                name: "Subcategories",
                schema: "core");

            migrationBuilder.DropTable(
                name: "Categories",
                schema: "core");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ServiceCatalogItems_Category",
                schema: "ops",
                table: "ServiceCatalogItems",
                sql: "[Category] <> 'food'");

            migrationBuilder.AddForeignKey(
                name: "FK_Units_UnitCategories_UnitCategoryId",
                schema: "core",
                table: "Units",
                column: "UnitCategoryId",
                principalSchema: "core",
                principalTable: "UnitCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
