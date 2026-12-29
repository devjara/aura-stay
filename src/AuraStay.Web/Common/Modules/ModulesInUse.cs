using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Common.Modules;

/// <summary>
/// Los módulos que cada negocio puede marcar como «No se usa» desde la matriz de permisos, o desde Propiedad si es el CMS. Todos empiezan en uso.
/// </summary>
public static class ModulesInUse
{
    private const string Prefix = "use:";

    /// <summary>Los que se pueden apagar sin dejar a medias a los demás.</summary>
    public static readonly IReadOnlySet<string> Optional = new HashSet<string>(StringComparer.Ordinal)
    {
        ModuleAccess.Cleaning, ModuleAccess.Supplies, ModuleAccess.Ical, ModuleAccess.Reports, ModuleAccess.Events,
        ModuleAccess.Restaurant, ModuleAccess.Luggage, ModuleAccess.LostProperty, ModuleAccess.Devices,
        ModuleAccess.Cms
    };

    /// <summary>La clave de <c>core.PropertyModules</c>, aparte de la del módulo contratado.</summary>
    public static string KeyFor(string module) => Prefix + module;

    /// <summary>Los módulos apagados según las filas de la propiedad.</summary>
    public static IReadOnlySet<string> Off(IEnumerable<(string Key, bool IsEnabled)> rows) =>
        rows.Where(r => !r.IsEnabled && r.Key.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(r => r.Key[Prefix.Length..])
            .Where(Optional.Contains)
            .ToHashSet(StringComparer.Ordinal);
}
