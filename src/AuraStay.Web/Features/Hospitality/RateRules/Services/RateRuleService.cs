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
public sealed class RateRuleService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    SessionUser session,
    IEditGuard guard, ILogger<RateRuleService> log)
{
    private List<M.RateRule>? _rules;
    private List<Unit>? _units;

    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Unidades de la propiedad, con su tarifa base.
    /// </summary>
    public IReadOnlyList<Unit> Units => _units ?? [];

    /// <summary>Todas las reglas de la propiedad, sin filtrar.</summary>
    public IReadOnlyList<M.RateRule> Rules => _rules ?? [];

    /// <summary>
    /// Trae reglas y unidades si aún no están en la instantánea.
    /// </summary>
    public async Task EnsureLoadedAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (_rules is not null && _units is not null)
            return;

        await ReloadAsync(db, ct);
    }

    /// <summary>Vuelve a leer las dos listas de la base.</summary>
    private async Task ReloadAsync(AppDbContext db, CancellationToken ct)
    {
        var units = await db.Units
            .AsNoTracking()
            .Include(u => u.Category)
            .OrderBy(u => u.Category!.SortOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(ct);

        _units = [.. units.Select(BookingMapping.ToModel)];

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

    /// <summary>
    /// Crea la misma regla en una o varias unidades.
    /// </summary>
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
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (unitNames.Count == 0 || through < from || days == RuleDays.None || ratePerNight <= 0m || priority is < 1 or > 10)
            return [];

        if (tenant.PropertyId is not { } propertyId)
        {
            log.LogWarning("Sesion sin propiedad: no se puede crear una regla de tarifa.");
            return [];
        }

        if (session.Id is not { } userId)
        {
            log.LogWarning("Sesion sin usuario: no se puede firmar la regla de tarifa.");
            return [];
        }

        var unitIds = await UnitIdsByNameAsync(db, unitNames, ct);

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

                ThroughDate = through,

                PriceOverride = ratePerNight,
                MinNights = Math.Max(1, minNights),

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
            throw new InvalidOperationException($"No se pudo guardar «{name}». Inténtalo de nuevo.");
        }

        log.LogInformation(
            "Reglas de tarifa creadas: {Cuantas} × «{Name}» · P{Priority} · {Estado}.",
            rows.Count, name, priority, isActive ? "activa" : "inactiva");

        await ReloadAsync(db, ct);

        var createdIds = rows.Select(r => r.Id).ToHashSet();

        return [.. Rules.Where(r => createdIds.Contains(r.Id))];
    }

    /// <summary>
    /// Guarda cambios en una regla. La unidad no se cambia.
    /// </summary>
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
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (through < from || days == RuleDays.None || ratePerNight <= 0m || priority is < 1 or > 10)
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

        await ReloadAsync(db, ct);

        return FindRule(id);
    }

    /// <summary>Prende o apaga una regla desde la propia fila.</summary>
    public async Task<M.RateRule?> SetActiveAsync(
        Guid id,
        bool isActive,
        CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.RateRules.FirstOrDefaultAsync(r => r.Id == id, ct);

        if (row is null)
            return null;

        row.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        log.LogInformation(
            "Regla de tarifa «{Name}» {Estado}.", row.Name, isActive ? "encendida" : "apagada");

        await ReloadAsync(db, ct);

        return FindRule(id);
    }

    /// <summary>
    /// Borra una regla.
    /// </summary>
    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.RateRules.FirstOrDefaultAsync(r => r.Id == id, ct);

        if (row is null)
            return false;

        db.RateRules.Remove(row);
        await db.SaveChangesAsync(ct);

        log.LogInformation("Regla de tarifa eliminada: «{Name}».", row.Name);

        await ReloadAsync(db, ct);

        return true;
    }

    /// <summary>
    /// Ids de las unidades nombradas, para traducir el borrador a filas.
    /// </summary>
    private async Task<Dictionary<string, Guid>> UnitIdsByNameAsync(AppDbContext db,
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

        CreatedOn = DateOnly.FromDateTime(row.CreatedAtUtc),

        CreatedBy = authorName ?? ""
    };
}
