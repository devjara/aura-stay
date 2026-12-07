using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Units.Models;

/// <summary>Qué parte del inventario se está mirando.</summary>
public enum UnitScope
{
    /// <summary>En venta y publicables. Es el estado por defecto.</summary>
    Active,

    /// <summary>Fuera de venta temporalmente. Siguen en el calendario.</summary>
    Maintenance,

    /// <summary>Retiradas del inventario.</summary>
    Inactive,

    /// <summary>Sin filtro de estado.</summary>
    All
}

/// <summary>
/// Tramos de capacidad.
/// </summary>
public enum UnitCapacityFilter
{
    Any,
    UpToTwo,
    ThreeToFour,
    FivePlus
}

/// <summary>
/// Lo que la barra de filtros deja elegir.
/// </summary>
public sealed record UnitFilter
{
    public string? Search { get; init; }

    /// <summary><c>null</c> es «todas las categorías».</summary>
    public Guid? CategoryId { get; init; }

    public UnitScope Scope { get; init; } = UnitScope.Active;

    public UnitCapacityFilter Capacity { get; init; } = UnitCapacityFilter.Any;

    /// <summary>Hay algo que limpiar. <c>Active</c> es el defecto, no un filtro puesto.</summary>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || CategoryId is not null
        || Scope != UnitScope.Active
        || Capacity != UnitCapacityFilter.Any;

    /// <summary>
    /// La unidad entra en el filtro.
    /// </summary>
    public bool Matches(StayUnit unit)
    {
        if (!MatchesSearch(unit) || !MatchesCategory(unit) || !MatchesCapacity(unit))
            return false;

        return Scope switch
        {
            UnitScope.Active => unit.Status == UnitStatus.Active,
            UnitScope.Maintenance => unit.Status == UnitStatus.Maintenance,
            UnitScope.Inactive => unit.Status == UnitStatus.Inactive,
            _ => true
        };
    }

    /// <summary>
    /// Busca en nombre y slug.
    /// </summary>
    private bool MatchesSearch(StayUnit unit)
    {
        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return unit.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || unit.Slug.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesCategory(StayUnit unit) =>
        CategoryId is not { } id || unit.CategoryId == id;

    /// <summary>
    /// El tramo mira la capacidad total, adultos y menores juntos.
    /// </summary>
    private bool MatchesCapacity(StayUnit unit) => Capacity switch
    {
        UnitCapacityFilter.UpToTwo => unit.Capacity <= 2,
        UnitCapacityFilter.ThreeToFour => unit.Capacity is >= 3 and <= 4,
        UnitCapacityFilter.FivePlus => unit.Capacity >= 5,
        _ => true
    };
}

public static class UnitFilterText
{
    public static string Label(this UnitScope scope) => scope switch
    {
        UnitScope.Active => "Activas",
        UnitScope.Maintenance => "En mantenimiento",
        UnitScope.Inactive => "Inactivas",
        _ => "Todos los estados"
    };

    public static string Label(this UnitCapacityFilter capacity) => capacity switch
    {
        UnitCapacityFilter.UpToTwo => "Hasta 2 huéspedes",
        UnitCapacityFilter.ThreeToFour => "3–4 huéspedes",
        UnitCapacityFilter.FivePlus => "5+ huéspedes",
        _ => "Cualquier capacidad"
    };
}

/// <summary>Cómo se está mirando la lista.</summary>
public enum UnitLayout
{
    Table,
    Cards
}

/// <summary>
/// Los cuatro números de la tira superior.
/// </summary>
public readonly record struct UnitKpis(
    int ActiveCount,
    int TotalCount,
    int MaintenanceCount,
    int InactiveCount,
    int TotalCapacity,
    decimal AverageBasePrice)
{
    public static readonly UnitKpis Empty = new(0, 0, 0, 0, 0, 0m);

    /// <summary>
    /// Los cuatro indicadores a partir del inventario entero.
    /// </summary>
    public static UnitKpis From(IReadOnlyList<StayUnit> all)
    {
        var active = all.Where(u => u.Status == UnitStatus.Active).ToList();

        return new UnitKpis(
            ActiveCount: active.Count,
            TotalCount: all.Count,
            MaintenanceCount: all.Count(u => u.Status == UnitStatus.Maintenance),
            InactiveCount: all.Count(u => u.Status == UnitStatus.Inactive),
            TotalCapacity: active.Sum(u => u.Capacity),
            AverageBasePrice: active.Count == 0
                ? 0m
                : Math.Round(active.Average(u => u.BasePrice), 2));
    }

    /// <summary>Unidades que hoy no se venden, sea por el motivo que sea.</summary>
    public int OutOfServiceCount => MaintenanceCount + InactiveCount;

    /// <summary>«7 / 8», que es como se lee de un vistazo cuántas faltan.</summary>
    public string ActiveLabel => $"{ActiveCount} / {TotalCount}";
}
