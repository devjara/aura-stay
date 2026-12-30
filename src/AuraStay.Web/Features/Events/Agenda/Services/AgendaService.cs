using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Agenda.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Agenda.Services;

/// <summary>
/// La agenda pública del resort, contra SQL Server.
/// </summary>
public sealed class AgendaService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly IEditGuard _guard;
    private readonly ILogger<AgendaService> _log;

    public AgendaService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, ILogger<AgendaService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _guard = guard;
        _log = log;
    }

    /// <summary>El día de hoy, fijado al construir el servicio.</summary>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// Toda la agenda, en orden de calendario.
    /// </summary>
    public async Task<IReadOnlyList<ActivityRow>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.ResortActivities
            .AsNoTracking()
            .OrderBy(a => a.ActivityDate)
            .ThenBy(a => a.StartTime)
            .ThenBy(a => a.Title)
            .Select(a => new ActivityRow(
                a.Id,
                a.Title,
                a.Description,
                a.ActivityDate,
                a.StartTime,
                a.EndTime,
                a.Location,
                a.Capacity,
                a.IsPublished)
            {
                Taken = a.Signups.Where(s => s.Booking!.Status != BookingStatus.Cancelled).Sum(s => s.People)
            })
            .ToListAsync(ct);
    }

    /// <summary>
    /// Las ubicaciones ya usadas, para el desplegable y las sugerencias.
    /// </summary>
    public async Task<IReadOnlyList<string>> LocationsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.ResortActivities
            .AsNoTracking()
            .Where(a => a.Location != null && a.Location != "")
            .Select(a => a.Location!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Guarda la actividad. Devuelve el error, o <c>null</c> si fue bien.
    /// </summary>
    public async Task<string?> SaveAsync(ActivityDraft draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var title = (draft.Title ?? "").Trim();

        if (AgendaRules.Problem(draft, Today) is { } problem)
            return problem;

        var location = string.IsNullOrWhiteSpace(draft.Location) ? null : draft.Location.Trim();
        var description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim();

        if (draft.Id is { } id)
        {
            await using var tx = await DbLocks.BeginAsync(db, DbLocks.Agenda(await PropertyIdAsync(db, ct)), ct);
            var entity = await db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

            if (entity is null)
                return "Esa actividad ya no existe.";

            if (await SignupQueries.ChangeProblemAsync(db, id, draft, ct) is { } outside)
                return outside;

            entity.Title = title;
            entity.Description = description;
            entity.ActivityDate = draft.Date;
            entity.StartTime = draft.StartTime;
            entity.EndTime = draft.EndTime;
            entity.Location = location;
            entity.Capacity = draft.Capacity;
            entity.IsPublished = draft.IsPublished;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return null;
        }

        var propertyId = await PropertyIdAsync(db, ct);

        foreach (var date in DatesFor(draft))
        {
            db.ResortActivities.Add(new E.ResortActivity
            {
                Id = Guid.NewGuid(),
                PropertyId = propertyId,
                Title = title,
                Description = description,
                ActivityDate = date,
                StartTime = draft.StartTime,
                EndTime = draft.EndTime,
                Location = location,
                Capacity = draft.Capacity,
                IsPublished = draft.IsPublished
            });
        }

        await db.SaveChangesAsync(ct);

        return null;
    }

    /// <summary>
    /// Las fechas en las que se da de alta un alta nueva.
    /// </summary>
    public static IReadOnlyList<DateOnly> DatesFor(ActivityDraft draft)
    {
        var dates = new SortedSet<DateOnly> { draft.Date };

        if (draft.RepeatOn.Count == 0)
            return [.. dates];

        var monday = AgendaWeek.Of(draft.Date).Monday;

        foreach (var day in draft.RepeatOn)
        {
            var offset = ((int)day + 6) % 7;

            dates.Add(monday.AddDays(offset));
        }

        return [.. dates];
    }

    /// <summary>
    /// Copia la actividad al día siguiente, como borrador.
    /// </summary>
    public async Task<string?> DuplicateAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var source = await db.ResortActivities.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, ct);

        if (source is null)
            return "Esa actividad ya no existe.";

        db.ResortActivities.Add(new E.ResortActivity
        {
            Id = Guid.NewGuid(),
            PropertyId = source.PropertyId,
            Title = source.Title,
            Description = source.Description,
            ActivityDate = source.ActivityDate.AddDays(1),
            StartTime = source.StartTime,
            EndTime = source.EndTime,
            Location = source.Location,
            Capacity = source.Capacity,
            IsPublished = false
        });

        await db.SaveChangesAsync(ct);

        return null;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (entity is null)
            return;

        db.ResortActivities.Remove(entity);

        await db.SaveChangesAsync(ct);
    }

    public async Task SetPublishedAsync(Guid id, bool published, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Events);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var entity = await db.ResortActivities.FirstOrDefaultAsync(a => a.Id == id, ct);

        if (entity is null)
            return;

        entity.IsPublished = published;

        await db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Actividad {Id} {Estado} en la web.", id, published ? "publicada" : "oculta");
    }

    /// <summary>
    /// La propiedad en la que se escribe.
    /// </summary>
    private async Task<Guid> PropertyIdAsync(AppDbContext db, CancellationToken ct)
    {
        if (_tenant.PropertyId is { } mine)
            return mine;

        return await db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstAsync(ct);
    }
}
