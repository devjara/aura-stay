using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Las reglas del negocio de las reglas de tarifa: resolver quién cobra,
/// decidir traslapes, ordenar la lista y medir los KPIs.
/// </summary>
/// <remarks>
/// <para>
/// <b>Estática y pura: se le pasan las reglas y contesta.</b> No sabe de dónde
/// salen —de SQL Server o de la lista que genera la semilla— y por eso puede
/// ser el único sitio donde estas decisiones están escritas.
/// </para>
/// <para>
/// <b>Por qué existe este archivo.</b> Al pasar la pantalla a SQL hubo que
/// elegir entre reescribir la resolución dentro del servicio nuevo o sacarla
/// de los dos. Reescribirla habría dejado dos copias del desempate de
/// prioridad —una en el servicio que cobra y otra en el que siembra—, que es
/// exactamente la forma de fallo que esta bitácora lleva anotada cuatro veces:
/// dos cuentas válidas de las que solo una usa el dato bueno, y ni el
/// compilador ni las pruebas distinguen cuál.
/// </para>
/// <para>
/// El efecto práctico es que las 33 pruebas que ya existían sobre el mock
/// siguen cubriendo la lógica que hoy usa la pantalla contra la base: lo que
/// cambió de dueño es el almacén, no el criterio.
/// </para>
/// </remarks>
public static class RateRuleResolution
{
    /// <summary>
    /// Qué regla fija el precio de una noche en una unidad. <c>null</c> =
    /// tarifa base.
    /// </summary>
    /// <remarks>
    /// Orden: <b>mayor prioridad</b> y, a igual prioridad, <b>la más
    /// reciente</b>. El desempate por fecha de alta es deliberado y no un
    /// detalle: sin él, dos reglas iguales dejarían el precio a merced del
    /// orden en que estén en la lista —que en SQL es el que quiera el
    /// planificador de consultas, sin ninguna promesa—. Que gane la última
    /// registrada además coincide con la intención: si alguien añade hoy una
    /// regla con la misma prioridad, es para corregir la de antes.
    /// </remarks>
    public static RateRule? Resolve(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly night) => rules
        .Where(r => r.UnitName == unitName && r.AppliesOn(night))
        .OrderByDescending(r => r.Priority)
        .ThenByDescending(r => r.CreatedOn)
        .FirstOrDefault();

    /// <summary>
    /// Tarifa que se cobraría esa noche: la de la regla que gana, o la base.
    /// </summary>
    public static decimal RateFor(
        IEnumerable<RateRule> rules,
        IReadOnlyList<Unit> units,
        string unitName,
        DateOnly night) =>
        Resolve(rules, unitName, night)?.RatePerNight ?? units.BaseRateOf(unitName);

    /// <summary>
    /// Reglas activas que comparten noches con el borrador, con el veredicto.
    /// </summary>
    /// <remarks>
    /// No bloquea el guardado —dos temporadas traslapadas son normales y para
    /// eso está la prioridad—, solo informa. Se comparan también los días de
    /// la semana: avisar de un cruce entre una regla de viernes a domingo y
    /// otra de lunes a jueves sería un falso positivo diario, y un aviso que
    /// salta siempre deja de leerse.
    ///
    /// Las reglas apagadas no cuentan: no cobran nada, así que no hay nada que
    /// disputar.
    /// </remarks>
    public static IReadOnlyList<RuleOverlap> FindOverlaps(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        DateOnly createdOn,
        Guid? excludeId = null)
    {
        if (through < from || days == RuleDays.None)
            return [];

        var draft = new RateRule
        {
            Id = excludeId ?? Guid.Empty,
            Name = "",
            UnitName = unitName,
            From = from,
            Through = through,
            Days = days,
            RatePerNight = 0m,
            Priority = priority,
            CreatedOn = createdOn
        };

        return
        [
            .. rules
                .Where(r => r.IsActive && r.Id != excludeId && draft.Overlaps(r))
                .Select(r => new RuleOverlap(r, Verdict(draft, r), SharedNights(draft, r)))
                .OrderByDescending(o => o.Other.Priority)
        ];
    }

    /// <summary>
    /// Mismo criterio que <see cref="Resolve"/>, por escrito una sola vez.
    /// </summary>
    public static OverlapVerdict Verdict(RateRule draft, RateRule other)
    {
        if (draft.Priority != other.Priority)
            return draft.Priority > other.Priority ? OverlapVerdict.ThisWins : OverlapVerdict.OtherWins;

        // Empate de prioridad: gana la más reciente. Un borrador nuevo lleva la
        // fecha de hoy, así que gana salvo que la otra sea también de hoy.
        return draft.CreatedOn >= other.CreatedOn
            ? OverlapVerdict.ThisWins
            : OverlapVerdict.OtherWins;
    }

    /// <summary>Noches que las dos reglas se disputan de verdad.</summary>
    public static int SharedNights(RateRule a, RateRule b)
    {
        var start = a.From > b.From ? a.From : b.From;
        var end = a.Through < b.Through ? a.Through : b.Through;

        var shared = a.Days & b.Days;
        var nights = 0;

        for (var day = start; day <= end; day = day.AddDays(1))
        {
            if (shared.Includes(day.DayOfWeek))
                nights++;
        }

        return nights;
    }

    /// <summary>
    /// Reglas que pasan el filtro, ordenadas como se leen.
    /// </summary>
    /// <remarks>
    /// Primero lo vigente, luego lo próximo, el archivo al final; y dentro de
    /// cada grupo, <b>mayor prioridad arriba</b>. Es el mismo orden en que se
    /// resuelve el precio, así que la primera fila de un traslape es la que
    /// gana: la tabla enseña la jerarquía en vez de obligar a reconstruirla.
    /// </remarks>
    public static IReadOnlyList<RateRule> Filter(
        IEnumerable<RateRule> rules,
        RateRuleFilter filter,
        DateOnly today) =>
    [
        .. rules
            .Where(r => filter.Matches(r, today))
            .OrderBy(r => PhaseRank(r.Phase(today)))
            .ThenByDescending(r => r.Priority)
            .ThenBy(r => r.From)
            .ThenBy(r => r.UnitName, StringComparer.Ordinal)
    ];

    private static int PhaseRank(RulePhase phase) => phase switch
    {
        RulePhase.Current => 0,
        RulePhase.Upcoming => 1,
        _ => 2
    };

    /// <summary>
    /// Las cuatro cifras de la cabecera, siempre sobre el total.
    /// </summary>
    /// <remarks>
    /// A propósito no recibe la lista filtrada: ver «0 activas» por haber
    /// filtrado por "Expiradas" haría que el KPI mintiera justo cuando alguien
    /// lo está usando para decidir si una temporada está puesta.
    /// </remarks>
    public static RateRuleKpis Kpis(
        IEnumerable<RateRule> rules,
        IReadOnlyList<Unit> units,
        DateOnly today)
    {
        var active = rules.Where(r => r.IsActive).ToList();

        var coveredUnits = active
            .Select(r => r.UnitName)
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        return new RateRuleKpis(
            ActiveRules: active.Count,

            // Vigencia y día de la semana: una regla de solo viernes no cobra
            // nada un martes, aunque su temporada esté en curso.
            CurrentToday: active.Count(r => r.AppliesOn(today)),

            NextSeason: active
                .Where(r => r.From > today)
                .OrderBy(r => r.From)
                .ThenByDescending(r => r.Priority)
                .FirstOrDefault(),

            CoveredUnits: coveredUnits.Count,
            TotalUnits: units.Count,

            UncoveredUnits: units
                .Where(u => !coveredUnits.Contains(u.Name))
                .Select(u => u.Name)
                .ToList());
    }
}
