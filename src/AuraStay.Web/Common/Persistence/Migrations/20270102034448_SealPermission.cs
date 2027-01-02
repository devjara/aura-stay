using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>El perfil Contador, con el permiso «Sello fiscal», en los negocios que no tengan uno con ese nombre. El administrador ya lo puede todo.</summary>
    public partial class SealPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DECLARE @added TABLE ([Id] uniqueidentifier NOT NULL);

                INSERT INTO [auth].[AccessRoles] ([Id], [PropertyId], [Name], [Description], [Color], [IsSystem], [CreatedAtUtc])
                OUTPUT inserted.[Id] INTO @added
                SELECT NEWID(), p.[Id], N'Contador', N'Facturas, datos fiscales y sello del negocio', N'primary', 0, SYSUTCDATETIME()
                FROM [core].[Properties] AS p
                WHERE EXISTS (SELECT 1 FROM [auth].[AccessRoles] AS r WHERE r.[PropertyId] = p.[Id])
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoles] AS r WHERE r.[PropertyId] = p.[Id] AND r.[Name] = N'Contador');

                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT a.[Id], m.[Module], 1, m.[CanEdit], 0
                FROM @added AS a
                CROSS JOIN (VALUES (N'reports', CAST(0 AS bit)), (N'payments', CAST(1 AS bit)), (N'properties', CAST(1 AS bit)), (N'seal', CAST(1 AS bit))) AS m ([Module], [CanEdit]);
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM [auth].[AccessRoleGrants] WHERE [Module] = N'seal';
                DELETE FROM [auth].[UserAccessExceptions] WHERE [Module] = N'seal';
                """);

        }
    }
}
