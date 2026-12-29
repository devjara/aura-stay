using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RestaurantServices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RestaurantSchedules_RestaurantId_DayOfWeek_MealPeriod",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                INSERT INTO core.Categories (Id, PropertyId, Catalog, Name, Tone, SortOrder)
                SELECT NEWID(), p.Id, N''meal_services'', v.Name, v.Tone, v.SortOrder
                FROM core.Properties p
                CROSS JOIN (VALUES
                    (N''Desayuno'', N''sand'', 10),
                    (N''Comida'', N''green'', 20),
                    (N''Cena'', N''lilac'', 30)) v (Name, Tone, SortOrder)
                ')
                """);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE s SET CategoryId = c.Id
                FROM restaurant.RestaurantSchedules s
                JOIN restaurant.Restaurants r ON r.Id = s.RestaurantId
                JOIN (VALUES
                    (N''breakfast'', N''Desayuno''),
                    (N''lunch'', N''Comida''),
                    (N''dinner'', N''Cena'')) v (Code, Name) ON v.Code = s.MealPeriod
                JOIN core.Categories c ON c.PropertyId = r.PropertyId AND c.Catalog = N''meal_services'' AND c.Name = v.Name
                ')
                """);

            migrationBuilder.DropColumn(
                name: "MealPeriod",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantSchedules_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantSchedules_RestaurantId_DayOfWeek_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules",
                columns: new[] { "RestaurantId", "DayOfWeek", "CategoryId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_RestaurantSchedules_Categories_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules",
                column: "CategoryId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RestaurantSchedules_Categories_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantSchedules_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.DropIndex(
                name: "IX_RestaurantSchedules_RestaurantId_DayOfWeek_CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.AddColumn<string>(
                name: "MealPeriod",
                schema: "restaurant",
                table: "RestaurantSchedules",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE s SET MealPeriod = CASE c.Name WHEN N''Desayuno'' THEN N''breakfast'' WHEN N''Comida'' THEN N''lunch'' ELSE N''dinner'' END
                FROM restaurant.RestaurantSchedules s
                JOIN core.Categories c ON c.Id = s.CategoryId;

                WITH Repeated AS (
                    SELECT s.Id, ROW_NUMBER() OVER (PARTITION BY s.RestaurantId, s.DayOfWeek, s.MealPeriod
                        ORDER BY CASE WHEN c.Name = N''Cena'' THEN 0 ELSE 1 END, s.OpenTime) AS Position
                    FROM restaurant.RestaurantSchedules s
                    JOIN core.Categories c ON c.Id = s.CategoryId
                )
                DELETE s FROM restaurant.RestaurantSchedules s JOIN Repeated r ON r.Id = s.Id WHERE r.Position > 1
                ')
                """);

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "restaurant",
                table: "RestaurantSchedules");

            migrationBuilder.Sql("DELETE FROM core.Categories WHERE Catalog = N'meal_services'");

            migrationBuilder.AlterColumn<string>(
                name: "MealPeriod",
                schema: "restaurant",
                table: "RestaurantSchedules",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RestaurantSchedules_RestaurantId_DayOfWeek_MealPeriod",
                schema: "restaurant",
                table: "RestaurantSchedules",
                columns: new[] { "RestaurantId", "DayOfWeek", "MealPeriod" },
                unique: true);
        }
    }
}
