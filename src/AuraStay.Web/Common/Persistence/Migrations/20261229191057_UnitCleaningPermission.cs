using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Las limpiezas de cada unidad y su permiso, con el nivel que daba el de Unidades. Housekeeping además las marca.
    /// </summary>
    public partial class UnitCleaningPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UnitCleanings",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PropertyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DirtyAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    StartedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReadyAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    ReadyByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitCleanings", x => x.Id);
                    table.CheckConstraint("CK_UnitCleanings_Order", "([StartedAtUtc] IS NULL OR [StartedAtUtc] >= [DirtyAtUtc]) AND ([ReadyAtUtc] IS NULL OR [ReadyAtUtc] >= [DirtyAtUtc])");
                    table.ForeignKey(
                        name: "FK_UnitCleanings_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalSchema: "core",
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UnitCleanings_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalSchema: "core",
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UnitCleanings_Units_UnitId",
                        column: x => x.UnitId,
                        principalSchema: "core",
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UnitCleanings_Users_ReadyByUserId",
                        column: x => x.ReadyByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UnitCleanings_Users_StartedByUserId",
                        column: x => x.StartedByUserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UnitCleanings_BookingId",
                schema: "ops",
                table: "UnitCleanings",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitCleanings_Open",
                schema: "ops",
                table: "UnitCleanings",
                column: "UnitId",
                unique: true,
                filter: "[ReadyAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UnitCleanings_PropertyId_ReadyAtUtc",
                schema: "ops",
                table: "UnitCleanings",
                columns: new[] { "PropertyId", "ReadyAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_UnitCleanings_ReadyByUserId",
                schema: "ops",
                table: "UnitCleanings",
                column: "ReadyByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitCleanings_StartedByUserId",
                schema: "ops",
                table: "UnitCleanings",
                column: "StartedByUserId");

            migrationBuilder.Sql("""
                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT g.[RoleId], N'cleaning', g.[CanView], CASE WHEN r.[Name] = N'Housekeeping' THEN g.[CanView] ELSE g.[CanEdit] END, g.[CanCritical]
                FROM [auth].[AccessRoleGrants] AS g
                JOIN [auth].[AccessRoles] AS r ON r.[Id] = g.[RoleId]
                WHERE g.[Module] = N'units'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoleGrants] AS existing
                                  WHERE existing.[RoleId] = g.[RoleId] AND existing.[Module] = N'cleaning');

                INSERT INTO [auth].[UserAccessExceptions] ([UserId], [Module], [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc])
                SELECT [UserId], N'cleaning', [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc]
                FROM [auth].[UserAccessExceptions] AS source
                WHERE source.[Module] = N'units'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[UserAccessExceptions] AS existing
                                  WHERE existing.[UserId] = source.[UserId] AND existing.[Module] = N'cleaning');

                UPDATE [auth].[AccessRoles] SET [Description] = N'Limpieza de unidades, control de insumos y objetos perdidos'
                WHERE [Name] = N'Housekeeping' AND [IsSystem] = 0 AND [Description] = N'Consulta de unidades, control de insumos y objetos perdidos';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM [auth].[AccessRoleGrants] WHERE [Module] = N'cleaning';
                DELETE FROM [auth].[UserAccessExceptions] WHERE [Module] = N'cleaning';

                UPDATE [auth].[AccessRoles] SET [Description] = N'Consulta de unidades, control de insumos y objetos perdidos'
                WHERE [Name] = N'Housekeeping' AND [IsSystem] = 0 AND [Description] = N'Limpieza de unidades, control de insumos y objetos perdidos';
                """);

            migrationBuilder.DropTable(
                name: "UnitCleanings",
                schema: "ops");
        }
    }
}
