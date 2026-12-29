using AuraStay.Web.Features.Admin.Roles.Models;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Los seis perfiles que se siembran en la base de pruebas.</summary>
public static class StaffRoleSeed
{
    public static readonly IReadOnlyList<RoleProfileCard> Roles =
    [
        Role("Administrador", "Acceso completo y administración de la propiedad", "primary", true, AccessCatalog.Modules.Select(x => x.Key).ToArray()),
        Role("Recepción", "Reservas, cobros y operación de recepción", "info", false, ["bookings", "pricing", "properties", "units", "cleaning", "supplies", "payments", "reports", "luggage", "lost-property", "notifications"]),
        Role("Coordinador de Eventos", "Seguimiento de solicitudes, agenda y eventos", "purple", false, ["bookings", "events", "restaurant", "reports"]),
        Role("Hostess / Restaurante", "Reservas de mesa, servicio y consulta de estancias", "warning", false, ["bookings", "restaurant"]),
        Role("Bell Desk / Equipaje", "Resguardo, entregas y objetos perdidos", "success", false, ["bookings", "luggage", "lost-property", "devices"]),
        Role("Housekeeping", "Limpieza de unidades, control de insumos y objetos perdidos", "secondary", false, ["units", "cleaning", "supplies", "lost-property"])
    ];

    private static RoleProfileCard Role(string name, string description, string color, bool system, string[] visible) =>
        new() { Name = name, Description = description, Color = color, Protected = system, Permissions = AccessCatalog.Modules.Select(module => new ModuleGrantRow(module.Key) { View = visible.Contains(module.Key), Edit = system || visible.Contains(module.Key) && module.Key is not ("reports" or "pricing" or "devices") && !(name == "Housekeeping" && module.Key == "units"), Critical = system }).ToList() };
}
