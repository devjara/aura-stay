using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuraStay.Web.Common.Persistence.Migrations
{
    /// <summary>
    /// Quién leyó cada aviso, por persona: lo ya leído queda leído para todos. Y los
    /// perfiles de partida en las propiedades que solo tienen el Administrador.
    /// </summary>
    public partial class NotificationReadsAndBaseRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationReads",
                schema: "notify",
                columns: table => new
                {
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationReads", x => new { x.NotificationId, x.UserId });
                    table.ForeignKey(
                        name: "FK_NotificationReads_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalSchema: "notify",
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NotificationReads_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "auth",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationReads_UserId",
                schema: "notify",
                table: "NotificationReads",
                column: "UserId");

            migrationBuilder.Sql("""
                INSERT INTO [notify].[NotificationReads] ([NotificationId], [UserId], [ReadAtUtc])
                SELECT n.[Id], u.[Id], n.[ReadAtUtc]
                FROM [notify].[Notifications] AS n
                JOIN [auth].[Users] AS u ON u.[PropertyId] = n.[PropertyId] OR u.[Role] = N'SuperAdmin'
                WHERE n.[Channel] = N'in_app' AND n.[ReadAtUtc] IS NOT NULL;
                """);

            migrationBuilder.Sql("""
                DECLARE @roles TABLE ([Name] nvarchar(60), [Description] nvarchar(200), [Color] nvarchar(20));
                INSERT INTO @roles VALUES
                    (N'Gerencia', N'Ve toda la operación, sus reportes y autoriza las acciones críticas.', N'purple'),
                    (N'Recepción', N'Reservas, cobros y operación de recepción', N'info'),
                    (N'Housekeeping', N'Consulta de unidades, control de insumos y objetos perdidos', N'secondary'),
                    (N'Bell Desk / Equipaje', N'Resguardo, entregas y objetos perdidos', N'success'),
                    (N'Hostess / Restaurante', N'Reservas de mesa, servicio y consulta de estancias', N'warning'),
                    (N'Meseros', N'Toma pedidos por silla, cobra la mesa y consulta la estancia del huésped.', N'success'),
                    (N'Cocina', N'Ve las comandas del restaurante y la carta.', N'warning'),
                    (N'Coordinador de Eventos', N'Seguimiento de solicitudes, agenda y eventos', N'purple');

                DECLARE @grants TABLE ([Name] nvarchar(60), [Module] nvarchar(40), [CanEdit] bit, [CanCritical] bit);
                INSERT INTO @grants VALUES
                    (N'Gerencia', N'appearance', 1, 1), (N'Gerencia', N'bookings', 1, 1), (N'Gerencia', N'cms', 1, 0),
                    (N'Gerencia', N'devices', 1, 0), (N'Gerencia', N'events', 1, 1), (N'Gerencia', N'ical', 1, 0),
                    (N'Gerencia', N'lost-property', 1, 1), (N'Gerencia', N'luggage', 1, 1), (N'Gerencia', N'notifications', 1, 0),
                    (N'Gerencia', N'payments', 1, 1), (N'Gerencia', N'pricing', 1, 1), (N'Gerencia', N'properties', 1, 1),
                    (N'Gerencia', N'reports', 1, 1), (N'Gerencia', N'restaurant', 1, 1), (N'Gerencia', N'supplies', 1, 1),
                    (N'Gerencia', N'units', 1, 1), (N'Gerencia', N'users', 1, 0), (N'Recepción', N'pricing', 0, 0),
                    (N'Recepción', N'reports', 0, 0), (N'Recepción', N'bookings', 1, 0), (N'Recepción', N'properties', 1, 0),
                    (N'Recepción', N'units', 1, 0), (N'Recepción', N'supplies', 1, 0), (N'Recepción', N'payments', 1, 0),
                    (N'Recepción', N'luggage', 1, 0), (N'Recepción', N'lost-property', 1, 0), (N'Recepción', N'notifications', 1, 0),
                    (N'Recepción', N'appearance', 1, 0), (N'Housekeeping', N'units', 0, 0), (N'Housekeeping', N'supplies', 1, 0),
                    (N'Housekeeping', N'lost-property', 1, 0), (N'Bell Desk / Equipaje', N'devices', 0, 0), (N'Bell Desk / Equipaje', N'bookings', 1, 0),
                    (N'Bell Desk / Equipaje', N'luggage', 1, 0), (N'Bell Desk / Equipaje', N'lost-property', 1, 0), (N'Hostess / Restaurante', N'bookings', 1, 0),
                    (N'Hostess / Restaurante', N'restaurant', 1, 0), (N'Meseros', N'bookings', 0, 0), (N'Meseros', N'restaurant', 1, 0),
                    (N'Cocina', N'restaurant', 1, 0), (N'Coordinador de Eventos', N'reports', 0, 0), (N'Coordinador de Eventos', N'bookings', 1, 0),
                    (N'Coordinador de Eventos', N'events', 1, 0), (N'Coordinador de Eventos', N'restaurant', 1, 0);

                DECLARE @created TABLE ([Id] uniqueidentifier, [Name] nvarchar(60));

                INSERT INTO [auth].[AccessRoles] ([Id], [PropertyId], [Name], [Description], [Color], [IsSystem], [CreatedAtUtc])
                OUTPUT inserted.[Id], inserted.[Name] INTO @created
                SELECT NEWID(), p.[Id], r.[Name], r.[Description], r.[Color], 0, SYSUTCDATETIME()
                FROM [core].[Properties] AS p
                CROSS JOIN @roles AS r
                WHERE NOT EXISTS (SELECT 1 FROM [auth].[AccessRoles] AS own WHERE own.[PropertyId] = p.[Id] AND own.[IsSystem] = 0);

                INSERT INTO [auth].[AccessRoleGrants] ([RoleId], [Module], [CanView], [CanEdit], [CanCritical])
                SELECT c.[Id], g.[Module], 1, g.[CanEdit], g.[CanCritical]
                FROM @created AS c
                JOIN @grants AS g ON g.[Name] = c.[Name];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationReads",
                schema: "notify");
        }
    }
}
