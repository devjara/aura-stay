using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Propiedad, Insumos y Objetos perdidos pasan a tener permiso propio, con
    /// el nivel que daba el de Unidades o el de Equipaje. El perfil Limpieza
    /// pasa a llamarse Housekeeping y se queda con Unidades, Insumos y Objetos perdidos.
    /// </summary>
    public partial class SplitInventoryAndLuggagePermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            Copy(migrationBuilder, "units", "properties");
            Copy(migrationBuilder, "units", "supplies");
            Copy(migrationBuilder, "luggage", "lost-property");

            migrationBuilder.Sql("""
                DELETE g
                FROM [auth].[AccessRoleGrants] AS g
                JOIN [auth].[AccessRoles] AS r ON r.[Id] = g.[RoleId]
                WHERE r.[Name] = N'Limpieza' AND r.[IsSystem] = 0 AND g.[Module] IN (N'properties', N'luggage', N'appearance');

                UPDATE g SET [CanEdit] = 1
                FROM [auth].[AccessRoleGrants] AS g
                JOIN [auth].[AccessRoles] AS r ON r.[Id] = g.[RoleId]
                WHERE r.[Name] = N'Limpieza' AND r.[IsSystem] = 0 AND g.[Module] = N'supplies' AND g.[CanView] = 1;

                UPDATE r SET [Name] = N'Housekeeping', [Description] = N'Consulta de unidades, control de insumos y objetos perdidos'
                FROM [auth].[AccessRoles] AS r
                WHERE r.[Name] = N'Limpieza' AND r.[IsSystem] = 0
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoles] AS other
                                  WHERE other.[PropertyId] = r.[PropertyId] AND other.[Name] = N'Housekeeping');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            Copy(migrationBuilder, "lost-property", "luggage");

            migrationBuilder.Sql("""
                DELETE FROM [auth].[AccessRoleGrants] WHERE [Module] IN (N'properties', N'supplies', N'lost-property');
                DELETE FROM [auth].[UserAccessExceptions] WHERE [Module] IN (N'properties', N'supplies', N'lost-property');

                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT g.[RoleId], N'appearance', g.[CanView], g.[CanEdit], g.[CanCritical]
                FROM [auth].[AccessRoleGrants] AS g
                JOIN [auth].[AccessRoles] AS r ON r.[Id] = g.[RoleId]
                WHERE r.[Name] = N'Housekeeping' AND r.[IsSystem] = 0 AND g.[Module] = N'units'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoleGrants] AS existing
                                  WHERE existing.[RoleId] = g.[RoleId] AND existing.[Module] = N'appearance');

                UPDATE r SET [Name] = N'Limpieza', [Description] = N'Consulta de unidades y registro de hallazgos'
                FROM [auth].[AccessRoles] AS r
                WHERE r.[Name] = N'Housekeeping' AND r.[IsSystem] = 0
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoles] AS other
                                  WHERE other.[PropertyId] = r.[PropertyId] AND other.[Name] = N'Limpieza');
                """);
        }

        /// <summary>Da a cada perfil y a cada excepción el módulo nuevo con el nivel que tenía en el de origen.</summary>
        private static void Copy(MigrationBuilder migrationBuilder, string source, string target)
        {
            migrationBuilder.Sql($"""
                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT [RoleId], N'{target}', [CanView], [CanEdit], [CanCritical]
                FROM [auth].[AccessRoleGrants] AS source
                WHERE source.[Module] = N'{source}'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoleGrants] AS existing
                                  WHERE existing.[RoleId] = source.[RoleId] AND existing.[Module] = N'{target}');
                """);

            migrationBuilder.Sql($"""
                INSERT INTO [auth].[UserAccessExceptions] ([UserId], [Module], [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc])
                SELECT [UserId], N'{target}', [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc]
                FROM [auth].[UserAccessExceptions] AS source
                WHERE source.[Module] = N'{source}'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[UserAccessExceptions] AS existing
                                  WHERE existing.[UserId] = source.[UserId] AND existing.[Module] = N'{target}');
                """);
        }
    }
}
