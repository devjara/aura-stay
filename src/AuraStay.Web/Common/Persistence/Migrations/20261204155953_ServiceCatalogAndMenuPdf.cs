using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ServiceCatalogAndMenuPdf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RestaurantMenuDocuments",
                schema: "restaurant",
                columns: table => new
                {
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RestaurantMenuDocuments", x => x.RestaurantId);
                    table.CheckConstraint("CK_RestaurantMenuDocuments_Size", "[SizeBytes] > 0 AND [SizeBytes] <= 10485760");
                    table.ForeignKey(
                        name: "FK_RestaurantMenuDocuments_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RestaurantMenuDocuments_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalSchema: "restaurant",
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RestaurantMenuDocuments_Users_UploadedByUserId",
                        column: x => x.UploadedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceCatalogItems",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Area = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceCatalogItems", x => x.Id);
                    table.CheckConstraint("CK_ServiceCatalogItems_Category", "[Category] <> 'food'");
                    table.CheckConstraint("CK_ServiceCatalogItems_Price", "[Price] >= 0");
                    table.ForeignKey(
                        name: "FK_ServiceCatalogItems_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantMenuDocuments_PropertyId",
                schema: "restaurant",
                table: "RestaurantMenuDocuments",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantMenuDocuments_UploadedByUserId",
                schema: "restaurant",
                table: "RestaurantMenuDocuments",
                column: "UploadedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCatalogItems_PropertyId_Name",
                schema: "ops",
                table: "ServiceCatalogItems",
                columns: new[] { "PropertyId", "Name" },
                unique: true);

            // La semilla de restaurantes escribió rutas /assets/menus/*.pdf que
            // nunca existieron en wwwroot: «Ver PDF» daba 404. Desde aquí el PDF
            // se sube y se sirve desde la base; esas rutas se vacían para que la
            // pantalla diga «Sin PDF», que es la verdad.
            migrationBuilder.Sql(
                "UPDATE [restaurant].[Restaurants] SET [MenuPdfUrl] = NULL WHERE [MenuPdfUrl] LIKE '/assets/menus/%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RestaurantMenuDocuments",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "ServiceCatalogItems",
                schema: "ops");
        }
    }
}
