using AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Security;

/// <summary>Un perfil de partida: qué ve, qué edita y qué autoriza.</summary>
public sealed record RoleTemplate(string Name, string Description, string Color,
    IReadOnlyList<string> View, IReadOnlyList<string> Edit, IReadOnlyList<string> Critical)
{
    /// <summary>El perfil listo para guardar en una propiedad.</summary>
    public AccessRole ToRole(Guid propertyId, DateTime nowUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        PropertyId = propertyId,
        Name = Name,
        Description = Description,
        Color = Color,
        CreatedAtUtc = nowUtc,
        Grants =
        [
            .. View.Union(Edit).Union(Critical).Select(module => new AccessRoleGrant
            {
                Module = module,
                CanView = true,
                CanEdit = Edit.Contains(module),
                CanCritical = Critical.Contains(module)
            })
        ]
    };
}

/// <summary>
/// Los perfiles con los que nace una propiedad. Son un punto de partida: el dueño los cambia en Usuarios y roles.
/// </summary>
public static class RoleTemplates
{
    public const string Reception = "Recepción";
    public const string Housekeeping = "Housekeeping";
    public const string BellDesk = "Bell Desk / Equipaje";
    public const string Hostess = "Hostess / Restaurante";
    public const string Waiters = "Meseros";
    public const string Kitchen = "Cocina";
    public const string Events = "Coordinador de Eventos";
    public const string Accounting = "Contador";

    public static readonly IReadOnlyList<RoleTemplate> All =
    [
        new(Reception, "Reservas, cobros y operación de recepción", "info",
            [ModuleAccess.Pricing, ModuleAccess.Reports],
            [ModuleAccess.Bookings, ModuleAccess.Properties, ModuleAccess.Units, ModuleAccess.Cleaning, ModuleAccess.Supplies, ModuleAccess.Payments,
                ModuleAccess.Luggage, ModuleAccess.LostProperty, ModuleAccess.Notifications, ModuleAccess.Appearance],
            []),
        new(Housekeeping, "Limpieza de unidades, control de insumos y objetos perdidos", "secondary",
            [ModuleAccess.Units],
            [ModuleAccess.Cleaning, ModuleAccess.Supplies, ModuleAccess.LostProperty],
            []),
        new(BellDesk, "Resguardo, entregas y objetos perdidos", "success",
            [ModuleAccess.Devices],
            [ModuleAccess.Bookings, ModuleAccess.Luggage, ModuleAccess.LostProperty],
            []),
        new(Hostess, "Reservas de mesa, servicio y consulta de estancias", "warning",
            [],
            [ModuleAccess.Bookings, ModuleAccess.Restaurant],
            []),
        new(Waiters, "Toma pedidos por silla, cobra la mesa y consulta la estancia del huésped.", "success",
            [ModuleAccess.Bookings],
            [ModuleAccess.Restaurant],
            []),
        new(Kitchen, "Ve las comandas del restaurante y la carta.", "warning",
            [],
            [ModuleAccess.Restaurant, ModuleAccess.Kitchen],
            []),
        new(Events, "Seguimiento de solicitudes, agenda y eventos", "purple",
            [ModuleAccess.Reports],
            [ModuleAccess.Bookings, ModuleAccess.Events, ModuleAccess.Restaurant],
            []),
        new(Accounting, "Facturas, datos fiscales y sello del negocio", "primary",
            [ModuleAccess.Reports],
            [ModuleAccess.Payments, ModuleAccess.Properties, ModuleAccess.Seal],
            [])
    ];
}
