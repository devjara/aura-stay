using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Apariencia pasa a tener permiso propio. Quien la abría con el de
    /// Inventario conserva el mismo nivel, también en las excepciones.
    /// </summary>
    public partial class SplitAppearancePermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT [RoleId], N'appearance', [CanView], [CanEdit], [CanCritical]
                FROM [auth].[AccessRoleGrants] AS source
                WHERE source.[Module] = N'units'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[AccessRoleGrants] AS existing
                                  WHERE existing.[RoleId] = source.[RoleId] AND existing.[Module] = N'appearance');
                """);

            migrationBuilder.Sql("""
                INSERT INTO [auth].[UserAccessExceptions] ([UserId], [Module], [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc])
                SELECT [UserId], N'appearance', [PropertyId], [CanView], [CanEdit], [CanCritical], [Reason], [GrantedByUserId], [GrantedByName], [CreatedAtUtc], [ExpiresAtUtc]
                FROM [auth].[UserAccessExceptions] AS source
                WHERE source.[Module] = N'units'
                  AND NOT EXISTS (SELECT 1 FROM [auth].[UserAccessExceptions] AS existing
                                  WHERE existing.[UserId] = source.[UserId] AND existing.[Module] = N'appearance');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM [auth].[AccessRoleGrants] WHERE [Module] = N'appearance';");
            migrationBuilder.Sql("DELETE FROM [auth].[UserAccessExceptions] WHERE [Module] = N'appearance';");
        }
    }
}
