using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.ManualBlocks.Models;

namespace AuraStay.Web.Features.Hospitality.ManualBlocks.Services;

/// <summary>Orden, filtro y KPIs de la lista de bloqueos. Puras, sobre bloqueos ya leídos.</summary>
public static class ManualBlockRules
{
    /// <summary>
    /// Lo que pasa el filtro: lo que está en curso primero (es lo que hay que
    /// resolver hoy), luego lo próximo por cercanía, y el historial al final
    /// del más reciente al más antiguo.
    /// </summary>
    public static IReadOnlyList<ManualBlock> Query(IEnumerable<ManualBlock> blocks, ManualBlockFilter filter, DateOnly today) =>
        [.. blocks
            .Where(b => filter.Matches(b, today))
            .OrderBy(b => PhaseRank(b.Phase(today)))
            .ThenBy(b => b.Phase(today) is BlockPhase.Finished ? -b.From.DayNumber : b.From.DayNumber)
            .ThenBy(b => b.UnitName, StringComparer.Ordinal)];

    /// <summary>
    /// Las cuatro cifras de la cabecera, siempre sobre el total: ver «0
    /// unidades bloqueadas hoy» por haber filtrado haría que la cifra mintiera
    /// justo cuando se usa para decidir si se puede vender.
    /// </summary>
    public static ManualBlockKpis Kpis(IReadOnlyList<ManualBlock> blocks, DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);
        var activeToday = blocks.Where(b => b.CoversNight(today)).ToList();

        return new ManualBlockKpis(
            BlockedUnitsToday: activeToday.Select(b => b.UnitName).Distinct(StringComparer.Ordinal).Count(),
            ScheduledNext30: blocks.Count(b => b.From > today && b.From <= today.AddDays(30)),
            NightsOffSaleThisMonth: blocks.Sum(b => b.NightsWithin(monthStart, nextMonthStart)),
            UnderMaintenanceToday: activeToday.Count(b => b.Kind == BlockKind.Maintenance));
    }

    /// <summary>Nombre del mes en curso, para el pie del KPI de noches.</summary>
    public static string MonthLabel(DateOnly today) => today.ToString("MMMM", Money.Culture);

    private static int PhaseRank(BlockPhase phase) => phase switch
    {
        BlockPhase.InProgress => 0,
        BlockPhase.Upcoming => 1,
        _ => 2
    };
}
