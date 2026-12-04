using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Restaurants_PropertyId",
                schema: "restaurant",
                table: "Restaurants");

            migrationBuilder.CreateTable(
                name: "Dishes",
                schema: "restaurant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsAvailableToday = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dishes", x => x.Id);
                    table.CheckConstraint("CK_Dishes_Price", "[Price] >= 0");
                    table.ForeignKey(
                        name: "FK_Dishes_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dishes_Restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalSchema: "restaurant",
                        principalTable: "Restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DishDietTags",
                schema: "restaurant",
                columns: table => new
                {
                    DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DishDietTags", x => new { x.DishId, x.Tag });
                    table.ForeignKey(
                        name: "FK_DishDietTags_Dishes_DishId",
                        column: x => x.DishId,
                        principalSchema: "restaurant",
                        principalTable: "Dishes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_PropertyId_Name",
                schema: "restaurant",
                table: "Restaurants",
                columns: new[] { "PropertyId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Dishes_PropertyId",
                schema: "restaurant",
                table: "Dishes",
                column: "PropertyId");

            migrationBuilder.CreateIndex(
                name: "IX_Dishes_RestaurantId_Name",
                schema: "restaurant",
                table: "Dishes",
                columns: new[] { "RestaurantId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DishDietTags",
                schema: "restaurant");

            migrationBuilder.DropTable(
                name: "Dishes",
                schema: "restaurant");

            migrationBuilder.DropIndex(
                name: "IX_Restaurants_PropertyId_Name",
                schema: "restaurant",
                table: "Restaurants");

            migrationBuilder.CreateIndex(
                name: "IX_Restaurants_PropertyId",
                schema: "restaurant",
                table: "Restaurants",
                column: "PropertyId");
        }
    }
}
