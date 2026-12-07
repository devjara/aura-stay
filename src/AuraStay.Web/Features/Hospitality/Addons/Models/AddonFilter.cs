using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Addons.Models;

/// <summary>Qué subconjunto del catálogo se está mirando.</summary>
public enum AddonScope
{
    /// <summary>Encendidos: lo que hoy se ofrece en el checkout web y en recepción.</summary>
    Active,

    /// <summary>Apagados a mano. Siguen existiendo y conservan sus ventas.</summary>
    Inactive,

    /// <summary>Sin filtro de estado.</summary>
    All
}

/// <summary>Filtro por forma de cobro.</summary>
public enum AddonPricingFilter
{
    All,
    PerStay,
    PerNight,
    PerGuest
}

/// <summary>
/// Lo que la barra de filtros deja elegir.
/// </summary>
public sealed record AddonFilter
{
    public string? Search { get; init; }

    public AddonScope Scope { get; init; } = AddonScope.Active;

    public AddonPricingFilter Pricing { get; init; } = AddonPricingFilter.All;

    /// <summary>Hay algo que limpiar. <c>Active</c> es el estado por defecto, no un filtro puesto.</summary>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Scope != AddonScope.Active
        || Pricing != AddonPricingFilter.All;

    /// <summary>
    /// El servicio entra en el filtro.
    /// </summary>
    public bool Matches(Addon addon)
    {
        if (!MatchesSearch(addon) || !MatchesPricing(addon))
            return false;

        return Scope switch
        {
            AddonScope.Active => addon.IsActive,
            AddonScope.Inactive => !addon.IsActive,
            _ => true
        };
    }

    /// <summary>
    /// Busca en nombre y descripción.
    /// </summary>
    private bool MatchesSearch(Addon addon)
    {
        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return addon.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || (addon.Description?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private bool MatchesPricing(Addon addon) => Pricing switch
    {
        AddonPricingFilter.PerStay => addon.PricingType == AddonPricingType.PerStay,
        AddonPricingFilter.PerNight => addon.PricingType == AddonPricingType.PerNight,
        AddonPricingFilter.PerGuest => addon.PricingType == AddonPricingType.PerGuest,
        _ => true
    };
}

public static class AddonFilterText
{
    public static string Label(this AddonScope scope) => scope switch
    {
        AddonScope.Active => "Activos",
        AddonScope.Inactive => "Inactivos",
        _ => "Todos los estados"
    };

    public static string Label(this AddonPricingFilter pricing) => pricing switch
    {
        AddonPricingFilter.PerStay => "Por estancia",
        AddonPricingFilter.PerNight => "Por noche",
        AddonPricingFilter.PerGuest => "Por huésped",
        _ => "Todos los tipos"
    };
}

/// <summary>
/// Los cuatro números de la tira superior.
/// </summary>
public readonly record struct AddonKpis(
    int ActiveCount,
    int SalesThisMonth,
    decimal RevenueThisMonth,
    TopAddon? TopSeller)
{
    public static readonly AddonKpis Empty = new(0, 0, 0m, null);
}

/// <summary>El servicio estrella del mes y lo que vendió.</summary>
public readonly record struct TopAddon(string Name, int Sales, decimal Revenue);
