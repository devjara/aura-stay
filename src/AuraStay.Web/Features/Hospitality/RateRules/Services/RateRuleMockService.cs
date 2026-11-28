using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Generador de la semilla de reglas de tarifa, y su almacén en memoria.
/// </summary>
/// <remarks>
/// <para>
/// <b>Ya no es lo que lee la pantalla.</b> Desde el apartado 25,
/// <c>/hospitality/rate-rules</c> y el simulador del motor leen
/// <see cref="RateRuleService"/>, que va contra <c>core.RateRules</c>. Esta
/// clase se queda por lo único que hace falta de ella: <b>generar la jerarquía
/// que siembra <c>DatabaseSeeder</c></b> —el traslape real, la regla expirada,
/// la apagada, la unidad sin cubrir y la que va por debajo de la base—, que es
/// trabajo de autor y no se saca de la base.
/// </para>
/// <para>
/// <b>El criterio ya no vive aquí.</b> Resolver, decidir traslapes, filtrar y
/// medir están en <see cref="RateRuleResolution"/>, compartido con el servicio
/// de verdad. Mientras estuvieran escritos dos veces, el que siembra y el que
/// cobra podían discrepar sin que el compilador ni las pruebas lo notaran: es
/// la forma de fallo de los dos <c>* 0.3m</c> del modal de alta.
/// </para>
/// <para>
/// Las unidades y su tarifa base se le siguen pidiendo a
/// <see cref="BookingMockService"/>, que es su dueño en la semilla.
/// </para>
/// </remarks>
public sealed class RateRuleMockService
{
    private readonly BookingMockService _bookings;
    private readonly List<RateRule> _rules;

    public RateRuleMockService(BookingMockService bookings)
    {
        _bookings = bookings;
        _rules = BuildRules(bookings.Units, bookings.Today);
    }

    public DateOnly Today => _bookings.Today;

    public IReadOnlyList<Unit> Units => _bookings.Units;

    public IReadOnlyList<RateRule> Rules => _rules;

    // ───────────────────── Resolución y consultas ─────────────────────
    // Todas delegan en RateRuleResolution, que es el mismo núcleo que usa
    // RateRuleService. Se conservan como métodos de instancia porque las 33
    // pruebas de RateRuleServiceTests entran por aquí, y lo que prueban —el
    // desempate, los veredictos, el orden de la lista, los KPIs— es
    // exactamente lo que hoy ejecuta la pantalla contra la base.

    /// <summary>Qué regla fija el precio de una noche. <c>null</c> = tarifa base.</summary>
    public RateRule? Resolve(string unitName, DateOnly night) =>
        RateRuleResolution.Resolve(_rules, unitName, night);

    /// <summary>Tarifa que se cobraría esa noche: la de la regla que gana, o la base.</summary>
    public decimal RateFor(string unitName, DateOnly night) =>
        RateRuleResolution.RateFor(_rules, Units, unitName, night);

    /// <summary>Reglas activas que comparten noches con el borrador, con el veredicto.</summary>
    public Task<IReadOnlyList<RuleOverlap>> FindOverlapsAsync(
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        Guid? excludeId = null,
        DateOnly? createdOn = null,
        CancellationToken ct = default) =>
        Task.FromResult(RateRuleResolution.FindOverlaps(
            _rules, unitName, from, through, days, priority, createdOn ?? Today, excludeId));

    /// <summary>Reglas que pasan el filtro, ordenadas como se leen.</summary>
    public Task<IReadOnlyList<RateRule>> QueryAsync(
        RateRuleFilter filter,
        CancellationToken ct = default) =>
        Task.FromResult(RateRuleResolution.Filter(_rules, filter, Today));

    public RateRule? FindRule(Guid id) => _rules.FirstOrDefault(r => r.Id == id);

    public RateRuleKpis CalculateKpis() => RateRuleResolution.Kpis(_rules, Units, Today);

    // ───────────────────────── Comandos ─────────────────────────

    /// <summary>
    /// Crea la misma regla en una o varias unidades.
    /// </summary>
    /// <remarks>
    /// Un traslape de reglas no es un fallo —la prioridad está justamente para
    /// eso—, así que no hay nada que rechazar. Lo único que se valida es la
    /// forma del dato, y eso lo hace el formulario antes de llegar.
    /// </remarks>
    public Task<IReadOnlyList<RateRule>> CreateManyAsync(
        IReadOnlyList<string> unitNames,
        string name,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        decimal ratePerNight,
        int minNights,
        int priority,
        bool isActive,
        string createdBy,
        CancellationToken ct = default)
    {
        if (unitNames.Count == 0 || through < from || days == RuleDays.None || ratePerNight <= 0m)
            return Task.FromResult<IReadOnlyList<RateRule>>([]);

        var created = unitNames
            .Select(unitName => new RateRule
            {
                Id = Guid.NewGuid(),
                Name = name,
                UnitName = unitName,
                From = from,
                Through = through,
                Days = days,
                RatePerNight = ratePerNight,
                MinNights = Math.Max(1, minNights),
                Priority = priority,
                IsActive = isActive,
                CreatedOn = Today,
                CreatedBy = createdBy
            })
            .ToList();

        _rules.AddRange(created);

        return Task.FromResult<IReadOnlyList<RateRule>>(created);
    }

    /// <summary>
    /// Guarda cambios en una regla. La unidad no se cambia.
    /// </summary>
    /// <remarks>
    /// <c>CreatedOn</c> se conserva: es lo que desempata los traslapes, y
    /// refrescarlo al editar haría que una regla ganara ventaja solo por
    /// haberle corregido una errata.
    /// </remarks>
    public Task<RateRule?> UpdateAsync(
        Guid id,
        string name,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        decimal ratePerNight,
        int minNights,
        int priority,
        bool isActive,
        CancellationToken ct = default)
    {
        if (through < from || days == RuleDays.None || ratePerNight <= 0m)
            return Task.FromResult<RateRule?>(null);

        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult<RateRule?>(null);

        var updated = _rules[index] with
        {
            Name = name,
            From = from,
            Through = through,
            Days = days,
            RatePerNight = ratePerNight,
            MinNights = Math.Max(1, minNights),
            Priority = priority,
            IsActive = isActive
        };

        _rules[index] = updated;

        return Task.FromResult<RateRule?>(updated);
    }

    /// <summary>Prende o apaga una regla desde la propia fila.</summary>
    public Task<RateRule?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult<RateRule?>(null);

        var updated = _rules[index] with { IsActive = isActive };
        _rules[index] = updated;

        return Task.FromResult<RateRule?>(updated);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult(false);

        _rules.RemoveAt(index);
        return Task.FromResult(true);
    }

    // ───────────────────────── Seed ─────────────────────────

    /// <summary>
    /// Reglas de prueba: una jerarquía completa para que la pantalla tenga algo
    /// que explicar.
    /// </summary>
    /// <remarks>
    /// Hacen falta casos concretos, así que no se sortean:
    ///
    /// <list type="bullet">
    /// <item>Un <b>traslape real</b> —temporada alta P10 sobre fin de semana
    /// P5 en la misma unidad— porque es la situación que la pantalla existe
    /// para aclarar.</item>
    /// <item>Una regla <b>expirada</b> y otra <b>apagada</b>, o dos de los
    /// cinco filtros de estado no tendrían nada que enseñar.</item>
    /// <item>Una <b>unidad sin reglas</b>, para que el aviso de cobertura
    /// incompleta se vea en la demo en vez de descubrirse en producción.</item>
    /// <item>Una regla <b>por debajo de la base</b>, que es lo que hace visible
    /// el micro-dato comparativo en azul.</item>
    /// </list>
    ///
    /// Las fechas son relativas a hoy salvo las temporadas de calendario
    /// (Navidad, Semana Santa), que van en su fecha de verdad: una "Navidad"
    /// que cayera en agosto haría dudar del resto.
    /// </remarks>
    private static List<RateRule> BuildRules(IReadOnlyList<Unit> units, DateOnly today)
    {
        if (units.Count == 0)
            return [];

        var rules = new List<RateRule>();

        void Add(
            string name,
            Unit unit,
            DateOnly from,
            DateOnly through,
            RuleDays days,
            decimal multiplier,
            int minNights,
            int priority,
            bool isActive,
            int daysCreatedAgo,
            string createdBy)
        {
            rules.Add(new RateRule
            {
                Id = Guid.NewGuid(),
                Name = name,
                UnitName = unit.Name,
                From = from,
                Through = through,
                Days = days,

                // La tarifa se siembra como múltiplo de la base y redondeada a
                // decenas: así el micro-dato comparativo da porcentajes
                // redondos y legibles en vez de "+14.73%".
                RatePerNight = Math.Round(unit.BaseRate * multiplier / 10m) * 10m,

                MinNights = minNights,
                Priority = priority,
                IsActive = isActive,
                CreatedOn = today.AddDays(-daysCreatedAgo),
                CreatedBy = createdBy
            });
        }

        // Navidad y fin de año: la siguiente temporada del calendario.
        var christmasFrom = new DateOnly(today.Year, 12, 18);
        var christmasThrough = new DateOnly(today.Year + 1, 1, 5);

        // Si ya pasó, se empuja al año siguiente: una temporada expirada no
        // puede ser la "próxima temporada" del KPI.
        if (christmasThrough < today)
        {
            christmasFrom = christmasFrom.AddYears(1);
            christmasThrough = christmasThrough.AddYears(1);
        }

        // ── Temporada alta de invierno: P10, toda la semana, varias unidades ──
        foreach (var unit in units.Take(4))
        {
            Add("Temporada Alta Invierno", unit,
                christmasFrom, christmasThrough, RuleDays.All,
                multiplier: 1.45m, minNights: 3, priority: 10,
                isActive: true, daysCreatedAgo: 40, createdBy: "Daniel Ortega");
        }

        // ── Fines de semana todo el año: P5. En las dos primeras unidades se
        //    cruza con la temporada alta, que es el traslape que hay que ver ──
        foreach (var unit in units.Take(5))
        {
            Add("Fin de Semana", unit,
                new DateOnly(today.Year, 1, 1), new DateOnly(today.Year + 1, 12, 31),
                RuleDays.FridayToSunday,
                multiplier: 1.20m, minNights: 2, priority: 5,
                isActive: true, daysCreatedAgo: 120, createdBy: "Daniel Ortega");
        }

        // ── Entre semana con descuento: por debajo de la base, en azul ──
        foreach (var unit in units.Skip(2).Take(3))
        {
            Add("Entre Semana Baja", unit,
                today.AddDays(-10), today.AddDays(120), RuleDays.MondayToThursday,
                multiplier: 0.90m, minNights: 1, priority: 1,
                isActive: true, daysCreatedAgo: 15, createdBy: "Lucía Herrera");
        }

        // ── Puente próximo: empieza en unos días, para el filtro "Próximas" ──
        Add("Puente de Noviembre", units[0],
            today.AddDays(9), today.AddDays(12), RuleDays.All,
            multiplier: 1.30m, minNights: 2, priority: 10,
            isActive: true, daysCreatedAgo: 5, createdBy: "Daniel Ortega");

        // ── Expirada: Semana Santa de este año ya pasada, o la del anterior ──
        var easterFrom = new DateOnly(today.Year, 3, 28);
        var easterThrough = new DateOnly(today.Year, 4, 6);

        if (easterThrough >= today)
        {
            easterFrom = easterFrom.AddYears(-1);
            easterThrough = easterThrough.AddYears(-1);
        }

        Add("Semana Santa", units[1],
            easterFrom, easterThrough, RuleDays.All,
            multiplier: 1.50m, minNights: 4, priority: 10,
            isActive: true, daysCreatedAgo: 240, createdBy: "Daniel Ortega");

        // ── Apagada: preparada pero sin encender, para el filtro "Inactivas" ──
        Add("Congreso Médico (borrador)", units[3],
            today.AddDays(45), today.AddDays(49), RuleDays.All,
            multiplier: 1.35m, minNights: 1, priority: 5,
            isActive: false, daysCreatedAgo: 2, createdBy: "Lucía Herrera");

        // Las tres últimas unidades se quedan a propósito sin ninguna regla:
        // así el aviso de cobertura incompleta aparece en la demo con la
        // tarjeta en ámbar y el pie en plural.

        return rules;
    }
}
