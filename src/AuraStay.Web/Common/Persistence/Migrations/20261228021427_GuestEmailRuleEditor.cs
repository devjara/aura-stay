using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GuestEmailRuleEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_GuestEmailRules_UpdatedByUserId",
                schema: "notify",
                table: "GuestEmailRules",
                column: "UpdatedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_GuestEmailRules_Users_UpdatedByUserId",
                schema: "notify",
                table: "GuestEmailRules",
                column: "UpdatedByUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GuestEmailRules_Users_UpdatedByUserId",
                schema: "notify",
                table: "GuestEmailRules");

            migrationBuilder.DropIndex(
                name: "IX_GuestEmailRules_UpdatedByUserId",
                schema: "notify",
                table: "GuestEmailRules");
        }
    }
}
