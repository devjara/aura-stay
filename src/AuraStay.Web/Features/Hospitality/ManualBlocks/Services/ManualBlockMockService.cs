using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;

namespace AuraStay.Web.Features.Hospitality.ManualBlocks.Services;

/// <summary>
/// Lista, filtra y mide los bloqueos manuales para la pantalla de operación.
/// </summary>
/// <remarks>
/// <b>No guarda bloqueos.</b> El dueño de los datos es
/// <see cref="AvailabilityMockService"/>, igual que el dueño de las reservas
/// es <c>BookingMockService</c>: este servicio solo añade lo que la lista
/// necesita y el calendario no —filtro, orden, KPIs y el alta en lote— y
/// delega cada mutación en el dueño.
///
/// Si tuviera su propia colección, liberar un bloqueo desde esta pantalla no
/// se vería en la cinta de Disponibilidad, y las dos vistas enseñarían
/// inventario distinto sin que nadie supiera cuál creer.
///
/// Scoped por la misma razón que los otros dos: la demo de un usuario no se
/// filtra a otra sesión.
/// </remarks>
public sealed class ManualBlockMockService
{
    private readonly AvailabilityMockService _availability;

    public ManualBlockMockService(AvailabilityMockService availability) =>
        _availability = availability;

    public DateOnly Today => _availability.Today;

    public IReadOnlyList<Unit> Units => _availability.Units;

    // ───────────────────────── Consultas ─────────────────────────

    /// <summary>
    /// Bloqueos que pasan el filtro, ordenados como los lee la operación.
    /// </summary>
    /// <remarks>
    /// El orden no es por fecha de inicio a secas: primero lo que está en
    /// curso (es lo que hay que resolver hoy), luego lo próximo por cercanía,
    /// y el historial al final de más reciente a más antiguo. Ordenar todo por
    /// <c>From</c> ascendente enterraría lo urgente debajo del archivo.
    /// </remarks>
    public Task<IReadOnlyList<ManualBlock>> QueryAsync(
        ManualBlockFilter filter,
        CancellationToken ct = default)
    {
        var today = Today;

        var result = _availability.Blocks
            .Where(b => filter.Matches(b, today))
            .OrderBy(b => PhaseRank(b.Phase(today)))
            .ThenBy(b => b.Phase(today) is BlockPhase.Finished
                ? -b.From.DayNumber
                : b.From.DayNumber)
            .ThenBy(b => b.UnitName, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult<IReadOnlyList<ManualBlock>>(result);
    }

    private static int PhaseRank(BlockPhase phase) => phase switch
    {
        BlockPhase.InProgress => 0,
        BlockPhase.Upcoming => 1,
        _ => 2
    };

    /// <summary>
    /// Las cuatro cifras de la cabecera, siempre sobre el total.
    /// </summary>
    /// <remarks>
    /// A propósito no recibe la lista filtrada: ver "0 unidades bloqueadas
    /// hoy" por haber filtrado por "Uso del dueño" haría que el KPI mintiera
    /// justo cuando alguien lo está usando para decidir si puede vender.
    /// </remarks>
    public ManualBlockKpis CalculateKpis()
    {
        var today = Today;
        var blocks = _availability.Blocks;

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);

        var activeToday = blocks.Where(b => b.CoversNight(today)).ToList();

        return new ManualBlockKpis(
            BlockedUnitsToday: activeToday
                .Select(b => b.UnitName)
                .Distinct(StringComparer.Ordinal)
                .Count(),

            ScheduledNext30: blocks.Count(b => b.From > today && b.From <= today.AddDays(30)),

            NightsOffSaleThisMonth: blocks.Sum(b => b.NightsWithin(monthStart, nextMonthStart)),

            UnderMaintenanceToday: activeToday.Count(b => b.Kind == BlockKind.Maintenance));
    }

    /// <summary>Nombre del mes en curso, para el pie del KPI de noches.</summary>
    public string MonthLabel => Today.ToString("MMMM", Money.Culture);

    public ManualBlock? FindBlock(Guid id) => _availability.FindBlock(id);

    // ───────────────────────── Comandos ─────────────────────────

    /// <summary>
    /// Crea el mismo bloqueo en una o varias unidades, en todo o nada.
    /// </summary>
    /// <remarks>
    /// Delega en el dueño a propósito: el calendario crea bloqueos también, y
    /// la regla de todo-o-nada tiene que ser la misma vista desde donde se
    /// cree. Reimplementarla aquí sería el primer paso para que las dos
    /// pantallas acabaran aceptando cosas distintas.
    /// </remarks>
    public Task<BlockBatchResult> CreateManyAsync(
        IReadOnlyList<string> unitNames,
        DateOnly from,
        DateOnly to,
        BlockKind kind,
        string? note,
        bool exportToIcal,
        string createdBy,
        CancellationToken ct = default) =>
        _availability.CreateBlocksAsync(
            unitNames, from, to, kind, note, exportToIcal, createdBy, ct);

    /// <summary>Guarda cambios en un bloqueo. Sin conflictos = hecho.</summary>
    public async Task<BlockBatchResult> UpdateAsync(
        Guid id,
        DateOnly from,
        DateOnly to,
        BlockKind kind,
        string? note,
        bool exportToIcal,
        CancellationToken ct = default)
    {
        var current = _availability.FindBlock(id);
        if (current is null)
            return new BlockBatchResult([], ["El bloqueo ya no existe."]);

        if (to <= from)
            return new BlockBatchResult([], ["El rango de fechas no es válido."]);

        var updated = await _availability.UpdateBlockAsync(
            id, from, to, kind, note, exportToIcal, ct);

        if (updated is not null)
            return new BlockBatchResult([updated], []);

        var reasons = await _availability.FindConflictsAsync(
            current.UnitName, from, to, ct, ignoreBlockId: id);

        return new BlockBatchResult([], reasons.Count > 0
            ? reasons.Select(r => $"{current.UnitName} · {r}").ToList()
            : ["No se pudo guardar el bloqueo."]);
    }

    /// <summary>
    /// Devuelve la unidad a la venta. El dueño decide si borra o acorta.
    /// </summary>
    public Task<bool> ReleaseAsync(Guid id, CancellationToken ct = default) =>
        _availability.ReleaseBlockAsync(id, ct);
}
