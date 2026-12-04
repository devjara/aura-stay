using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;
using M = AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Reglas de tarifa contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.RateRules</c> lleva filtro
/// global por propiedad en <c>AppDbContext</c>, así que ninguna lectura de
/// este archivo nombra <c>PropertyId</c>. Al escribir sí hace falta, y sale de
/// <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Y el criterio tampoco.</b> Resolver quién cobra, decidir traslapes,
/// ordenar la lista y medir los KPIs están en
/// <see cref="RateRuleResolution"/>, que es estático y puro. Este archivo solo
/// traduce filas a modelos y modelos a filas. Es deliberado: la alternativa
/// era reescribir el desempate de prioridad aquí y dejar la copia del mock
/// —que sigue siendo el generador de la semilla— como segunda verdad del
/// mismo dato.
/// </para>
/// <para>
/// <b>Por qué hay una instantánea en memoria.</b> La pantalla pregunta
/// «¿quién cobra esta noche?» una vez por noche de la estancia y el simulador
/// del motor lo hace para los catorce días de la cinta: resolver contra la
/// base sería un viaje por noche. Las reglas de una propiedad son decenas de
/// filas —el mismo orden de magnitud que el catálogo de extras o de cupones, y
/// allí se decidió lo mismo—, así que se leen una vez por circuito y las
/// escrituras refrescan la copia. Cuando dejen de ser decenas, la vuelta es
/// paginar la tabla, no resolver fila a fila contra SQL.
/// </para>
/// <para>
/// <b>Lo que esta pantalla todavía no cambia:</b> el precio que se cobra de
/// verdad. <c>PricingEngineMock</c> sigue con su recargo fijo de fin de semana
/// y no consulta estas reglas. Lo que cambió hoy es que las reglas ya no se
/// regeneran en cada arranque: editarlas persiste, y el día que el motor las
/// lea no habrá que volver a sembrarlas.
/// </para>
/// </remarks>
public sealed class RateRuleService(
    AppDbContext db,
    ITenantContext tenant,
    SessionUser session,
    ILogger<RateRuleService> log)
{
    private List<M.RateRule>? _rules;
    private List<Unit>? _units;

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Unidades de la propiedad, con su tarifa base.
    /// </summary>
    /// <remarks>
    /// <b>Todas, no solo las vendibles</b>, al contrario que el catálogo del
    /// alta de reservas. Una unidad en mantenimiento no se vende hoy pero
    /// vuelve, y su temporada alta tiene que estar puesta antes: dejarla fuera
    /// haría que el KPI de cobertura dijera «8 de 8» escondiendo justo la que
    /// falta por configurar.
    /// </remarks>
    public IReadOnlyList<Unit> Units => _units ?? [];

    /// <summary>Todas las reglas de la propiedad, sin filtrar.</summary>
    /// <remarks>
    /// La consume el simulador de <c>/hospitality/pricing</c>, que necesita la
    /// jerarquía entera para explicar por qué gana una.
    /// </remarks>
    public IReadOnlyList<M.RateRule> Rules => _rules ?? [];

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>
    /// Trae reglas y unidades si aún no están en la instantánea.
    /// </summary>
    /// <remarks>
    /// Público porque el simulador del motor lee <see cref="Rules"/> y
    /// <see cref="Units"/> directamente, sin pasar por
    /// <see cref="QueryAsync"/>: sin esto, la primera carga de esa pantalla
    /// vería las dos listas vacías y concluiría que no hay reglas.
    /// </remarks>
    public async Task EnsureLoadedAsync(CancellationToken ct = default)
    {
        if (_rules is not null && _units is not null)
            return;

        await ReloadAsync(ct);
    }

    /// <summary>Vuelve a leer las dos listas de la base.</summary>
    private async Task ReloadAsync(CancellationToken ct)
    {
        var units = await db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .OrderBy(u => u.Category!.SortOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);

        _units = [.. units.Select(BookingMapping.ToModel)];

        // El nombre del autor sale de auth.Users, igual que en Pagos y
        // Solicitudes: CreatedByUserId es una FK, no un texto. Si el usuario
        // ya no existe, la fila se queda sin firma en vez de desaparecer de la
        // tabla: el LEFT JOIN es lo que lo garantiza.
        var rows = await (
            from r in db.RateRules.AsNoTracking()
            join u in db.Units.AsNoTracking() on r.UnitId equals u.Id
            join a in db.Users.AsNoTracking() on r.CreatedByUserId equals a.Id into authors
            from a in authors.DefaultIfEmpty()
            select new
            {
                Rule = r,
                UnitName = u.Name,
                AuthorName = a != null ? a.FullName : null
            }).ToListAsync(ct);

        _rules = [.. rows.Select(x => ToModel(x.Rule, x.UnitName, x.AuthorName))];
    }

    /// <summary>Reglas que pasan el filtro, ordenadas como se leen.</summary>
    public async Task<IReadOnlyList<M.RateRule>> QueryAsync(
        RateRuleFilter filter,
        CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);

        return RateRuleResolution.Filter(Rules, filter, Today);
    }

    public RateRuleKpis CalculateKpis() =>
        RateRuleResolution.Kpis(Rules, Units, Today);

    public M.RateRule? FindRule(Guid id) => Rules.FirstOrDefault(r => r.Id == id);

    /// <summary>Qué regla fija el precio de una noche. <c>null</c> = tarifa base.</summary>
    public M.RateRule? Resolve(string unitName, DateOnly night) =>
        RateRuleResolution.Resolve(Rules, unitName, night);

    public decimal RateFor(string unitName, DateOnly night) =>
        RateRuleResolution.RateFor(Rules, Units, unitName, night);

    /// <summary>Reglas activas que se pisan con el borrador, con el veredicto.</summary>
    public async Task<IReadOnlyList<RuleOverlap>> FindOverlapsAsync(
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        Guid? excludeId = null,
        DateOnly? createdOn = null,
        CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);

        return RateRuleResolution.FindOverlaps(
            Rules, unitName, from, through, days, priority, createdOn ?? Today, excludeId);
    }

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Crea la misma regla en una o varias unidades.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Aquí sí entra todo: a diferencia de un bloqueo, un traslape de reglas
    /// no es un fallo —la prioridad está justamente para eso—, así que no hay
    /// nada que rechazar. Lo único que se valida es la forma del dato.
    /// </para>
    /// <para>
    /// <b>No es todo-o-nada por elección, sino porque es una sola
    /// transacción</b>: las filas se añaden al contexto y se guardan de un
    /// golpe, así que o entran las cuatro cabañas o ninguna. En el mock esto
    /// era una lista en memoria y la distinción no existía.
    /// </para>
    /// </remarks>
    public async Task<IReadOnlyList<M.RateRule>> CreateManyAsync(
        IReadOnlyList<string> unitNames,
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
        if (unitNames.Count == 0 || through < from || days == RuleDays.None || ratePerNight <= 0m)
            return [];

        if (tenant.PropertyId is not { } propertyId)
        {
            log.LogWarning("Sesion sin propiedad: no se puede crear una regla de tarifa.");
            return [];
        }

        // core.RateRules.CreatedByUserId no admite null: una regla sin autor no
        // se puede escribir, y es correcto que no se pueda. Sin sesión no hay
        // a quién atribuirla, así que se rechaza en vez de inventar un GUID.
        if (session.Id is not { } userId)
        {
            log.LogWarning("Sesion sin usuario: no se puede firmar la regla de tarifa.");
            return [];
        }

        var unitIds = await UnitIdsByNameAsync(unitNames, ct);

        if (unitIds.Count != unitNames.Count)
        {
            log.LogWarning(
                "Alta de reglas con {Faltan} unidad(es) desconocida(s); no se guarda nada.",
                unitNames.Count - unitIds.Count);

            return [];
        }

        var createdAtUtc = DateTime.UtcNow;

        var rows = unitNames
            .Select(unitName => new E.RateRule
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                UnitId = unitIds[unitName],
                Name = name,
                StartDate = from,

                // Through inclusiva en el modelo, ThroughDate inclusiva en la
                // tabla. El nombre distinto es lo que evita confundirla con el
                // EndDate exclusivo de los bloqueos.
                ThroughDate = through,

                PriceOverride = ratePerNight,
                MinNights = Math.Max(1, minNights),

                // Las dos máscaras ponen el lunes en el bit 0, así que el valor
                // numérico se conserva y la conversión es un cast.
                DaysOfWeekMask = (D.RuleDaysMask)(byte)days,

                Priority = priority,
                IsActive = isActive,
                CreatedByUserId = userId,
                CreatedAtUtc = createdAtUtc
            })
            .ToList();

        db.RateRules.AddRange(rows);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            log.LogWarning(ex, "No se pudieron crear las reglas «{Name}».", name);
            return [];
        }

        log.LogInformation(
            "Reglas de tarifa creadas: {Cuantas} × «{Name}» · P{Priority} · {Estado}.",
            rows.Count, name, priority, isActive ? "activa" : "inactiva");

        await ReloadAsync(ct);

        var createdIds = rows.Select(r => r.Id).ToHashSet();

        return [.. Rules.Where(r => createdIds.Contains(r.Id))];
    }

    /// <summary>
    /// Guarda cambios en una regla. La unidad no se cambia.
    /// </summary>
    /// <remarks>
    /// Mover una regla de unidad es quitarle la temporada a una y dársela a
    /// otra; con el botón de duplicar al lado, hacerlo en dos pasos es más
    /// claro y deja rastro de las dos.
    ///
    /// <c>CreatedAtUtc</c> se conserva: es lo que desempata los traslapes, y
    /// refrescarlo al editar haría que una regla ganara ventaja solo por
    /// haberle corregido una errata. La columna lleva ese comentario escrito
    /// en la entidad por el mismo motivo.
    /// </remarks>
    public async Task<M.RateRule?> UpdateAsync(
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
            return null;

        var row = await db.RateRules.FirstOrDefaultAsync(r => r.Id == id, ct);

        if (row is null)
            return null;

        row.Name = name;
        row.StartDate = from;
        row.ThroughDate = through;
        row.PriceOverride = ratePerNight;
        row.MinNights = Math.Max(1, minNights);
        row.DaysOfWeekMask = (D.RuleDaysMask)(byte)days;
        row.Priority = priority;
        row.IsActive = isActive;

        await db.SaveChangesAsync(ct);

        log.LogInformation("Regla de tarifa actualizada: «{Name}» · P{Priority}.", name, priority);

        await ReloadAsync(ct);

        return FindRule(id);
    }

    /// <summary>Prende o apaga una regla desde la propia fila.</summary>
    public async Task<M.RateRule?> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken ct = default)
    {
        var row = await db.RateRules.FirstOrDefaultAsync(r => r.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Regla de tarifa «{Name}» {Estado}.", row.Name, isActive ? "encendida" : "apagada");

        await ReloadAsync(ct);

        return FindRule(id);
    }

    /// <summary>
    /// Borra una regla.
    /// </summary>
    /// <remarks>
    /// <b>Borrado físico, al revés que extras y cupones.</b> Una regla de
    /// tarifa no deja rastro al que apuntar: las reservas guardan sus noches
    /// en <c>core.BookingNightlyRates</c> con el importe ya resuelto, así que
    /// quitar la regla no reescribe ningún histórico. Un extra o un cupón sí
    /// tienen filas que los referencian por FK, y por eso allí el borrado es
    /// lógico.
    /// </remarks>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.RateRules.FirstOrDefaultAsync(r => r.Id == id, ct);

        if (row is null)
            return false;

        db.RateRules.Remove(row);
        await db.SaveChangesAsync(ct);

        log.LogInformation("Regla de tarifa eliminada: «{Name}».", row.Name);

        await ReloadAsync(ct);

        return true;
    }

    // ───────────────────────── Apoyo ─────────────────────────

    /// <summary>
    /// Ids de las unidades nombradas, para traducir el borrador a filas.
    /// </summary>
    /// <remarks>
    /// Esto es el precio de que el modelo de vista identifique la unidad por
    /// nombre mientras la tabla usa <c>Units.Id</c>: cada escritura tiene que
    /// volver a buscarla. Está anotado en la bitácora como el primer trabajo
    /// pendiente del mapeo.
    /// </remarks>
    private async Task<Dictionary<string, Guid>> UnitIdsByNameAsync(
        IReadOnlyList<string> names,
        CancellationToken ct)
    {
        var wanted = names.ToHashSet(StringComparer.Ordinal);

        var rows = await db.Units
            .AsNoTracking()
            .Where(u => wanted.Contains(u.Name))
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct);

        return rows.ToDictionary(u => u.Name, u => u.Id, StringComparer.Ordinal);
    }

    /// <remarks>
    /// Interna y estática porque el alta de reservas la usa para recotizar
    /// contra las mismas reglas: dos traducciones de la fila acabarían
    /// diciendo precios distintos.
    /// </remarks>
    internal static M.RateRule ToModel(E.RateRule row, string unitName, string? authorName) => new()
    {
        Id = row.Id,
        Name = row.Name,
        UnitName = unitName,
        From = row.StartDate,
        Through = row.ThroughDate,
        Days = (RuleDays)(byte)row.DaysOfWeekMask,
        RatePerNight = row.PriceOverride,
        MinNights = row.MinNights,
        Priority = row.Priority,
        IsActive = row.IsActive,

        // La tabla guarda el instante UTC; la pantalla solo enseña el día, que
        // es lo que desempata. Convertir a local aquí movería la fecha de alta
        // de las reglas creadas de madrugada.
        CreatedOn = DateOnly.FromDateTime(row.CreatedAtUtc),

        CreatedBy = authorName ?? ""
    };
}
