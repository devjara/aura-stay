using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Las áreas de atención como lista, el responsable de cada parte de un pedido y los participantes de las actividades.
    /// </summary>
    public partial class GuestRequestsAndActivitySignups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Area",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Area",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.AddColumn<Guid>(
                name: "AreaId",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ActivitySignups",
                schema: "events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActivityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    People = table.Column<int>(type: "int", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivitySignups", x => x.Id);
                    table.CheckConstraint("CK_ActivitySignups_People", "[People] >= 1");
                    table.ForeignKey(
                        name: "FK_ActivitySignups_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActivitySignups_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ActivitySignups_ResortActivities_ActivityId",
                        column: x => x.ActivityId,
                        principalSchema: "events",
                        principalTable: "ResortActivities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActivitySignups_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceOrderLines_AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines",
                column: "AssignedToUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCatalogItems_AreaId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "AreaId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivitySignups_ActivityId_BookingId",
                schema: "events",
                table: "ActivitySignups",
                columns: new[] { "ActivityId", "BookingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActivitySignups_BookingId",
                schema: "events",
                table: "ActivitySignups",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivitySignups_CreatedByUserId",
                schema: "events",
                table: "ActivitySignups",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivitySignups_PropertyId",
                schema: "events",
                table: "ActivitySignups",
                column: "PropertyId");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCatalogItems_Categories_AreaId",
                schema: "ops",
                table: "ServiceCatalogItems",
                column: "AreaId",
                principalSchema: "core",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceOrderLines_Users_AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines",
                column: "AssignedToUserId",
                principalSchema: "auth",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                EXEC(N'
                INSERT INTO core.Categories (Id, PropertyId, Catalog, Name, Tone, SortOrder)
                SELECT NEWID(), a.PropertyId, N''service_areas'', a.Name,
                    CHOOSE((a.Position - 1) % 6 + 1, N''blue'', N''peach'', N''green'', N''lilac'', N''sand'', N''pink''), a.Position * 10
                FROM (SELECT PropertyId, LTRIM(RTRIM(Area)) AS Name, ROW_NUMBER() OVER (PARTITION BY PropertyId ORDER BY LTRIM(RTRIM(Area))) AS Position
                      FROM ops.ServiceCatalogItems WHERE LTRIM(RTRIM(Area)) <> N'''' GROUP BY PropertyId, LTRIM(RTRIM(Area))) a;

                UPDATE i SET AreaId = c.Id
                FROM ops.ServiceCatalogItems i
                JOIN core.Categories c ON c.PropertyId = i.PropertyId AND c.Catalog = N''service_areas'' AND c.Name = LTRIM(RTRIM(i.Area));
                ')
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCatalogItems_Categories_AreaId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropForeignKey(
                name: "FK_ServiceOrderLines_Users_AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines");

            migrationBuilder.DropTable(
                name: "ActivitySignups",
                schema: "events");

            migrationBuilder.DropIndex(
                name: "IX_ServiceOrderLines_AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCatalogItems_AreaId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "AssignedToUserId",
                schema: "ops",
                table: "ServiceOrderLines");

            migrationBuilder.DropColumn(
                name: "AreaId",
                schema: "ops",
                table: "ServiceCatalogItems");

            migrationBuilder.AlterColumn<string>(
                name: "Area",
                schema: "ops",
                table: "ServiceOrderLines",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "Area",
                schema: "ops",
                table: "ServiceCatalogItems",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.Sql("DELETE FROM [core].[Categories] WHERE [Catalog] = N'service_areas';");
        }
    }
}
