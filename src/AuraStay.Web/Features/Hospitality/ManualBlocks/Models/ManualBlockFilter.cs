using AuraStay.Web.Features.Hospitality.Availability.Models;

namespace AuraStay.Web.Features.Hospitality.ManualBlocks.Models;

/// <summary>
/// Qué subconjunto de bloqueos pide la barra de estado.
/// </summary>
/// <remarks>
/// No es lo mismo que <see cref="BlockPhase"/>: la fase describe un bloqueo
/// suelto y esto describe una consulta. Por defecto se entra en
/// <see cref="ActiveAndUpcoming"/> porque lo que la operación necesita ver al
/// abrir la pantalla es qué tiene fuera de venta ahora y qué viene; el
/// historial se pide aparte cuando alguien lo busca.
/// </remarks>
public enum BlockListScope
{
    /// <summary>En curso hoy y los que están por empezar.</summary>
    ActiveAndUpcoming = 0,

    /// <summary>Solo lo que cubre la noche de hoy.</summary>
    InProgressToday = 1,

    /// <summary>Solo historial: ya liberados.</summary>
    Finished = 2,

    /// <summary>Todo, sin recorte temporal.</summary>
    All = 3
}

/// <summary>
/// Filtros de la lista de bloqueos manuales.
/// </summary>
/// <remarks>
/// Record inmutable, igual que <c>BookingFilter</c>: la barra no guarda estado
/// propio, emite un filtro nuevo con <c>with</c> y la página decide. Así el
/// filtro que se ve en pantalla y el que se consultó son siempre el mismo.
/// </remarks>
public sealed record ManualBlockFilter
{
    /// <summary>Texto libre: unidad, motivo o nota.</summary>
    public string? Search { get; init; }

    public BlockListScope Scope { get; init; } = BlockListScope.ActiveAndUpcoming;

    public BlockKind? Kind { get; init; }

    public string? UnitName { get; init; }

    /// <summary>
    /// True si hay algo que limpiar. El alcance por defecto no cuenta: es el
    /// estado de reposo de la pantalla, no un filtro que alguien puso.
    /// </summary>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Scope != BlockListScope.ActiveAndUpcoming
        || Kind is not null
        || UnitName is not null;

    /// <summary>Decide si un bloqueo entra, dado el día de hoy.</summary>
    public bool Matches(ManualBlock block, DateOnly today)
    {
        var phase = block.Phase(today);

        var scopeOk = Scope switch
        {
            BlockListScope.ActiveAndUpcoming => phase is not BlockPhase.Finished,
            BlockListScope.InProgressToday => phase is BlockPhase.InProgress,
            BlockListScope.Finished => phase is BlockPhase.Finished,
            _ => true
        };

        if (!scopeOk)
            return false;

        if (Kind is { } kind && block.Kind != kind)
            return false;

        if (UnitName is { } unit && !string.Equals(block.UnitName, unit, StringComparison.Ordinal))
            return false;

        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return Contains(block.UnitName, needle)
            || Contains(block.Kind.Label(), needle)
            || Contains(block.Note, needle)
            || Contains(block.CreatedBy, needle);
    }

    private static bool Contains(string? haystack, string needle) =>
        haystack is not null && haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Etiquetas del alcance, para el desplegable.</summary>
public static class ManualBlockFilterDisplay
{
    public static string Label(this BlockListScope scope) => scope switch
    {
        BlockListScope.ActiveAndUpcoming => "Activos y próximos",
        BlockListScope.InProgressToday => "En curso hoy",
        BlockListScope.Finished => "Finalizados",
        BlockListScope.All => "Todos",
        _ => scope.ToString()
    };
}
