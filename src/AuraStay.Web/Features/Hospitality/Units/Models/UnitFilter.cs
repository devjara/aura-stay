using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Units.Models;

/// <summary>Qué parte del inventario se está mirando.</summary>
/// <remarks>
/// Reproduce <see cref="UnitStatus"/> con un «todas» delante, igual que
/// <c>AddonPricingFilter</c> hace con el tipo de cobro. Se escribe como enum
/// propio y no se reutiliza el del dominio con un nulo porque un
/// <c>select</c> necesita un valor para la opción «todas».
/// </remarks>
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
/// <remarks>
/// Tres tramos y no un número exacto porque la pregunta que trae quien abre
/// esta pantalla es «¿qué tengo para una pareja / para una familia / para un
/// grupo?», no «¿qué unidades caben exactamente cuatro?». Los cortes salen de
/// las ocho unidades del inventario: los loft y cabañas quedan en «hasta 2»,
/// las suites en «3–4», y la villa sola en «5+».
/// </remarks>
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
/// <remarks>
/// Un <c>record</c> inmutable, como los filtros de las otras vistas: la barra
/// no guarda estado propio, emite uno nuevo y la página decide.
/// </remarks>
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
    /// <remarks>
    /// Vive en el filtro y no en el servicio para que la página pueda
    /// preguntarlo sin ir a la base: al cambiar el estado de una unidad desde
    /// su fila hace falta saber si con eso se sale de la lista, y avisar,
    /// porque una fila que desaparece sin explicación parece un borrado.
    /// </remarks>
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
    /// <remarks>
    /// También en el slug, y no por completitud: el slug es lo que aparece en
    /// la URL de la web pública, así que quien llega aquí desde un enlace roto
    /// —«/suites/cabana-marea no carga»— trae el slug y no el nombre.
    /// </remarks>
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
    /// <remarks>
    /// Total y no solo adultos: quien busca sitio para una familia de cuatro
    /// no distingue si el cuarto duerme en el sofá cama. Filtrar por
    /// <c>MaxAdults</c> escondería una suite de 3+1 a quien busca «3–4».
    /// </remarks>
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
/// <remarks>
/// Vive en el modelo y no como un <c>bool</c> en la página porque el toggle lo
/// lee y lo escribe, y un <c>bool esTabla</c> obliga a recordar en cada sitio
/// cuál de los dos es <c>true</c>.
/// </remarks>
public enum UnitLayout
{
    Table,
    Cards
}

/// <summary>
/// Los cuatro números de la tira superior.
/// </summary>
/// <remarks>
/// <para>
/// Hablan del inventario entero y no de lo que el filtro deja ver, igual que
/// en Cupones, Reglas de tarifa y Extras.
/// </para>
/// <para>
/// Es un <c>readonly record struct</c> con todos los miembros de valor, así
/// que el <c>Equals</c> generado compara como se espera. <b>Si algún día se le
/// añade una lista hay que escribirlo a mano</b>, por lo que ya pasó con
/// <c>RateRuleKpis</c>.
/// </para>
/// </remarks>
/// <param name="ActiveCount">Unidades en venta.</param>
/// <param name="TotalCount">Unidades del inventario, en cualquier estado.</param>
/// <param name="MaintenanceCount">Fuera de venta temporalmente.</param>
/// <param name="InactiveCount">Retiradas del inventario.</param>
/// <param name="TotalCapacity">Huéspedes que caben sumando solo las activas.</param>
/// <param name="AverageBasePrice">Tarifa base media de las activas.</param>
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
    /// <remarks>
    /// <para>
    /// Vive aquí y no en el servicio porque <b>lo llaman dos</b>: la página,
    /// que ya tiene la lista leída y no quiere repetir la consulta en cada
    /// recarga, y <c>UnitService.CalculateKpisAsync</c>, para quien tenga el
    /// servicio y no la lista. Con una copia en cada sitio bastaría cambiar
    /// el criterio en uno para que la tira y el servicio dieran cifras
    /// distintas del mismo inventario, y nada lo delataría.
    /// </para>
    /// <para>
    /// <b>La capacidad y la tarifa media cuentan solo las activas</b>, y es la
    /// decisión que más cambia lo que se lee. Una villa de ocho plazas en
    /// mantenimiento no es aforo disponible: sumarla prometería a gerencia una
    /// capacidad que el calendario no puede vender.
    /// </para>
    /// </remarks>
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
