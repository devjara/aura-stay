using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Las reglas puras de la ficha de acceso: cómo queda cada módulo, cómo se lee un cobro y qué fondo se acepta.
/// </summary>
public static class StaffCardRules
{
    public const decimal MaxFloat = 1_000_000m;

    public const string FloatMessage = "El fondo debe ser cero o más, hasta un millón y con hasta dos decimales.";

    /// <summary>
    /// Cada módulo con lo que dice el perfil y cómo queda con las excepciones vigentes encima.
    /// </summary>
    public static IReadOnlyList<StaffCardModule> Modules(
        IReadOnlyDictionary<string, (bool View, bool Edit, bool Critical)> profile,
        IReadOnlyList<AccessExceptionRow> exceptions, DateTime nowUtc)
    {
        var active = exceptions.Where(x => x.ExpiresAtUtc is null || x.ExpiresAtUtc > nowUtc).ToList();
        var effective = AccessExceptions.Apply(profile,
            active.Select(x => new AccessException(x.Module, x.View, x.Edit, x.Critical, x.ExpiresAtUtc)), nowUtc);

        return
        [
            .. AccessCatalog.Modules.Select(m =>
            {
                var before = profile.TryGetValue(m.Key, out var p) ? p : default;
                var after = effective.TryGetValue(m.Key, out var e) ? e : default;
                return new StaffCardModule(m.Key, m.ShortName, m.Group,
                    Level(before), Level(after), after.View, active.Any(x => x.Module == m.Key)) { EffectiveEdit = after is { View: true, Edit: true } or { View: true, Critical: true }, EffectiveCritical = after is { View: true, Critical: true }, ProfileCritical = before is { View: true, Critical: true } };
            })
        ];
    }

    /// <summary>El icono de cada módulo, el mismo que usa el menú.</summary>
    public static string ModuleIcon(string module) => module switch
    {
        ModuleAccess.Bookings => "ti ti-calendar-event",
        ModuleAccess.Pricing => "ti ti-tag",
        ModuleAccess.Properties => "ti ti-building-community",
        ModuleAccess.Units => "ti ti-bed",
        ModuleAccess.Cleaning => "ti ti-sparkles",
        ModuleAccess.Supplies => "ti ti-box",
        ModuleAccess.Payments => "ti ti-credit-card",
        ModuleAccess.Seal => "ti ti-certificate",
        ModuleAccess.Ical => "ti ti-refresh",
        ModuleAccess.Reports => "ti ti-file-analytics",
        ModuleAccess.Cms => "ti ti-layout-board",
        ModuleAccess.Events => "ti ti-confetti",
        ModuleAccess.Restaurant => "ti ti-tools-kitchen-2",
        ModuleAccess.Kitchen => "ti ti-flame",
        ModuleAccess.Luggage => "ti ti-luggage",
        ModuleAccess.LostProperty => "ti ti-search",
        ModuleAccess.Notifications => "ti ti-bell",
        ModuleAccess.Devices => "ti ti-devices",
        ModuleAccess.Users => "ti ti-user-shield",
        ModuleAccess.Appearance => "ti ti-palette",
        _ => "ti ti-puzzle"
    };

    /// <summary>El nivel de un módulo como lo lee alguien de gerencia.</summary>
    public static string Level((bool View, bool Edit, bool Critical) grant) =>
        !grant.View ? "Sin acceso" : grant.Critical ? "Además, acciones críticas" : grant.Edit ? "Ver y editar" : "Ver";

    /// <summary>
    /// El fondo propio de una persona. Vacío quiere decir que recibe el del hotel.
    /// </summary>
    public static decimal? NormalizeFloat(decimal? amount)
    {
        if (amount is not { } value)
            return null;

        if (value < 0 || value > MaxFloat || decimal.Round(value, 2) != value)
            throw new InvalidOperationException(FloatMessage);

        return value;
    }
}
