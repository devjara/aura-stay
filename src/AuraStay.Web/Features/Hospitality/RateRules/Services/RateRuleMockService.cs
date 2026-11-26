using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Veredicto de un traslape: quién fija el precio en las noches compartidas.
/// </summary>
public enum OverlapVerdict
{
    /// <summary>La regla que se está editando manda.</summary>
    ThisWins = 0,

    /// <summary>Manda la otra: la que se edita no se notará en esas noches.</summary>
    OtherWins = 1
}

/// <summary>Un traslape concreto, ya resuelto.</summary>
/// <remarks>
/// Trae el veredicto hecho y no solo las dos reglas: el aviso del formulario
/// y el precio que cobrará el motor tienen que salir de la misma comparación,
/// o el aviso acabará prometiendo algo que no pasa.
/// </remarks>
public sealed record RuleOverlap(RateRule Other, OverlapVerdict Verdict, int SharedNights);

/// <summary>
/// Dueño de las reglas de tarifa: las guarda, las resuelve y las mide.
/// </summary>
/// <remarks>
/// Las unidades y su tarifa base se le piden a <see cref="BookingMockService"/>,
/// que es su dueño, igual que hacen Disponibilidad y Bloqueos manuales. Una
/// copia de las tarifas base aquí se desincronizaría del catálogo en la
/// primera subida de precios.
///
/// Scoped, como los demás, para que la demo de un usuario no se filtre a otra
/// sesión.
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

    // ───────────────────────── Resolución ─────────────────────────

    /// <summary>
    /// Qué regla fija el precio de una noche en una unidad. Null = tarifa base.
    /// </summary>
    /// <remarks>
    /// Esta es la pregunta que contestará el motor de precios, y la razón de
    /// que la pantalla exista: con dos temporadas traslapadas, gerencia tiene
    /// que poder predecir qué se cobra.
    ///
    /// Orden: <b>mayor prioridad</b> y, a igual prioridad, <b>la más
    /// reciente</b>. El desempate por fecha de alta es deliberado y no un
    /// detalle: sin él, dos reglas iguales dejarían el precio a merced del
    /// orden en que estén en la lista, que cambia al editar cualquiera. Que
    /// gane la última registrada además coincide con la intención —si alguien
    /// añade hoy una regla con la misma prioridad, es para corregir la de
    /// antes.
    /// </remarks>
    public RateRule? Resolve(string unitName, DateOnly night) => _rules
        .Where(r => r.UnitName == unitName && r.AppliesOn(night))
        .OrderByDescending(r => r.Priority)
        .ThenByDescending(r => r.CreatedOn)
        .FirstOrDefault();

    /// <summary>Tarifa que se cobraría esa noche: la de la regla que gana, o la base.</summary>
    public decimal RateFor(string unitName, DateOnly night) =>
        Resolve(unitName, night)?.RatePerNight ?? Units.BaseRateOf(unitName);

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
    public Task<IReadOnlyList<RuleOverlap>> FindOverlapsAsync(
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        Guid? excludeId = null,
        DateOnly? createdOn = null,
        CancellationToken ct = default)
    {
        if (through < from || days == RuleDays.None)
            return Task.FromResult<IReadOnlyList<RuleOverlap>>([]);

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
            CreatedOn = createdOn ?? Today
        };

        var overlaps = _rules
            .Where(r => r.IsActive && r.Id != excludeId && draft.Overlaps(r))
            .Select(r => new RuleOverlap(r, Verdict(draft, r), SharedNights(draft, r)))
            .OrderByDescending(o => o.Other.Priority)
            .ToList();

        return Task.FromResult<IReadOnlyList<RuleOverlap>>(overlaps);
    }

    /// <summary>
    /// Mismo criterio que <see cref="Resolve"/>, por escrito una sola vez.
    /// </summary>
    private static OverlapVerdict Verdict(RateRule draft, RateRule other)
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
    private static int SharedNights(RateRule a, RateRule b)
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

    // ───────────────────────── Consultas ─────────────────────────

    /// <summary>
    /// Reglas que pasan el filtro, ordenadas como se leen.
    /// </summary>
    /// <remarks>
    /// Primero lo vigente, luego lo próximo, el archivo al final; y dentro de
    /// cada grupo, <b>mayor prioridad arriba</b>. Es el mismo orden en que se
    /// resuelve el precio, así que la primera fila de un traslape es la que
    /// gana: la tabla enseña la jerarquía en vez de obligar a reconstruirla.
    /// </remarks>
    public Task<IReadOnlyList<RateRule>> QueryAsync(
        RateRuleFilter filter,
        CancellationToken ct = default)
    {
        var today = Today;

        var result = _rules
            .Where(r => filter.Matches(r, today))
            .OrderBy(r => PhaseRank(r.Phase(today)))
            .ThenByDescending(r => r.Priority)
            .ThenBy(r => r.From)
            .ThenBy(r => r.UnitName, StringComparer.Ordinal)
            .ToList();

        return Task.FromResult<IReadOnlyList<RateRule>>(result);
    }

    private static int PhaseRank(RulePhase phase) => phase switch
    {
        RulePhase.Current => 0,
        RulePhase.Upcoming => 1,
        _ => 2
    };

    public RateRule? FindRule(Guid id) => _rules.FirstOrDefault(r => r.Id == id);

    public RateRuleKpis CalculateKpis()
    {
        var today = Today;

        var active = _rules.Where(r => r.IsActive).ToList();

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
            TotalUnits: Units.Count,

            UncoveredUnits: Units
                .Where(u => !coveredUnits.Contains(u.Name))
                .Select(u => u.Name)
                .ToList());
    }

    // ───────────────────────── Comandos ─────────────────────────

    /// <summary>
    /// Crea la misma regla en una o varias unidades.
    /// </summary>
    /// <remarks>
    /// Aquí sí entra todo: a diferencia de un bloqueo, un traslape de reglas no
    /// es un fallo —la prioridad está justamente para eso—, así que no hay nada
    /// que rechazar. Lo único que se valida es la forma del dato, y eso lo hace
    /// el formulario antes de llegar.
    ///
    /// Aplicar Navidad a cuatro cabañas iguales en un solo golpe es el caso que
    /// pidió el diseño; crearlas una a una invita a que la cuarta se quede sin
    /// temporada.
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
    /// Mover una regla de unidad es quitarle la temporada a una y dársela a
    /// otra; con el botón de duplicar al lado, hacerlo en dos pasos es más
    /// claro y deja rastro de las dos.
    ///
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
