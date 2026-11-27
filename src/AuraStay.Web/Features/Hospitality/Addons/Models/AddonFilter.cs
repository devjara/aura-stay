using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Addons.Models;

/// <summary>Qué subconjunto del catálogo se está mirando.</summary>
/// <remarks>
/// Tres estados y no seis como en Cupones, y no por ahorrar: un extra no
/// caduca ni se agota. Lo único que lo saca de la venta es el interruptor, así
/// que inventar estados derivados sería ofrecer filtros que siempre devuelven
/// lo mismo.
/// </remarks>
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
/// <remarks>
/// Reproduce <see cref="AddonPricingType"/> con un «todos» delante. Se escribe
/// como enum propio y no se reutiliza el del dominio con un nulo porque un
/// <c>select</c> necesita un valor para la opción «todos», y un
/// <c>AddonPricingType?</c> obligaría a tratar el nulo en cada comparación.
/// </remarks>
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
/// <remarks>
/// Un <c>record</c> inmutable, como los filtros de las otras vistas: la barra
/// no guarda estado propio, emite uno nuevo y la página decide. Así no hay dos
/// copias del filtro que puedan desincronizarse.
/// </remarks>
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
    /// <remarks>
    /// Vive en el filtro y no en el servicio para que la página pueda
    /// preguntarlo sin ir a la base: al apagar un extra desde su fila hace
    /// falta saber si con eso se sale de la lista, y avisar, porque una fila
    /// que desaparece sin explicación parece un borrado.
    /// </remarks>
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
    /// <remarks>
    /// También en la descripción, al revés que el buscador de Cupones, que
    /// solo mira el código: ahí se busca una etiqueta exacta que alguien
    /// dictó, y aquí se busca «masaje» sin recordar si la ficha se llama
    /// «Masaje en suite» o «Spa a domicilio».
    /// </remarks>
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
/// <remarks>
/// <para>
/// Hablan del catálogo entero y no de lo que el filtro deja ver, igual que en
/// Cupones y Reglas de tarifa: un KPI que cambiara al teclear en el buscador
/// no sería un indicador, sería un recuento de la tabla.
/// </para>
/// <para>
/// Es un <c>readonly record struct</c> con todos los miembros de valor, así
/// que el <c>Equals</c> generado compara como se espera. <b>Si algún día se le
/// añade una lista hay que escribirlo a mano</b>, por lo que ya pasó con
/// <c>RateRuleKpis</c>: un miembro de referencia se compara por referencia y
/// dos cálculos del mismo estado salen distintos.
/// </para>
/// </remarks>
/// <param name="ActiveCount">Extras encendidos, visibles en checkout y motor.</param>
/// <param name="SalesThisMonth">Veces que se contrató un extra este mes.</param>
/// <param name="RevenueThisMonth">Dinero que generaron los extras este mes.</param>
/// <param name="TopSeller">El más vendido del mes, o <c>null</c> si no hubo ventas.</param>
public readonly record struct AddonKpis(
    int ActiveCount,
    int SalesThisMonth,
    decimal RevenueThisMonth,
    TopAddon? TopSeller)
{
    public static readonly AddonKpis Empty = new(0, 0, 0m, null);
}

/// <summary>El servicio estrella del mes y lo que vendió.</summary>
/// <remarks>
/// Lleva el importe además del nombre porque el KPI sin cifra no dice si es
/// una estrella de verdad: el más vendido de un mes flojo puede ser una sola
/// venta, y el número es lo que lo pone en contexto.
/// </remarks>
public readonly record struct TopAddon(string Name, int Sales, decimal Revenue);
