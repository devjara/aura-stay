using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PropertyLongStay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LongStayMinNights",
                schema: "core",
                table: "Properties",
                type: "int",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<decimal>(
                name: "LongStayPercent",
                schema: "core",
                table: "Properties",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Properties_LongStay",
                schema: "core",
                table: "Properties",
                sql: "[LongStayPercent] >= 0 AND [LongStayPercent] <= 50 AND [LongStayMinNights] BETWEEN 2 AND 365");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Properties_LongStay",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "LongStayMinNights",
                schema: "core",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "LongStayPercent",
                schema: "core",
                table: "Properties");
        }
    }
}
