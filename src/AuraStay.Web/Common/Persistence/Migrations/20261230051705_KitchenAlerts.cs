using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Cuándo quedó listo cada platillo y el permiso de Cocina, para el perfil del mismo nombre y el administrador.
    /// </summary>
    public partial class KitchenAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReadyAtUtc",
                schema: "restaurant",
                table: "TableOrderLines",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TableOrderLines_Ready",
                schema: "restaurant",
                table: "TableOrderLines",
                sql: "[ReadyAtUtc] IS NULL OR [SentAtUtc] IS NOT NULL");

            migrationBuilder.Sql("""
                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT g.[RoleId], N'kitchen', g.[CanView], g.[CanEdit], g.[CanCritical]
                FROM [auth].[AccessRoleGrants] AS g
                JOIN [auth].[AccessRoles] AS r ON r.[Id] = g.[RoleId]
                WHERE g.[Module] = N'restaurant' AND (r.[IsSystem] = 1 OR r.[Name] = N'Cocina')
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoleGrants] AS existing
                                  WHERE existing.[RoleId] = g.[RoleId] AND existing.[Module] = N'kitchen');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM [auth].[AccessRoleGrants] WHERE [Module] = N'kitchen';
                DELETE FROM [auth].[UserAccessExceptions] WHERE [Module] = N'kitchen';
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_TableOrderLines_Ready",
                schema: "restaurant",
                table: "TableOrderLines");

            migrationBuilder.DropColumn(
                name: "ReadyAtUtc",
                schema: "restaurant",
                table: "TableOrderLines");
        }
    }
}
