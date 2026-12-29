using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DishPhotosAndCustomTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhotoPublicId",
                schema: "restaurant",
                table: "Dishes",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DishCustomTags",
                schema: "restaurant",
                columns: table => new
                {
                    DishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DishCustomTags", x => new { x.DishId, x.Label });
                    table.ForeignKey(
                        name: "FK_DishCustomTags_Dishes_DishId",
                        column: x => x.DishId,
                        principalSchema: "restaurant",
                        principalTable: "Dishes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DishCustomTags",
                schema: "restaurant");

            migrationBuilder.DropColumn(
                name: "PhotoPublicId",
                schema: "restaurant",
                table: "Dishes");
        }
    }
}
