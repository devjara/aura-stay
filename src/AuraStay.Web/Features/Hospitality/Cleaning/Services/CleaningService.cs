using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Cleaning.Services;

/// <summary>La pestaña Limpieza de Inicio: qué unidades faltan y marcarlas. No lee huéspedes ni saldos.</summary>
public sealed class CleaningService(IDbContextFactory<AppDbContext> factory, ITenantContext tenant, SessionUser user, IEditGuard guard, TimeProvider clock)
{
    private const string Changed = "Otra persona acaba de cambiar esta unidad. Revisa cómo quedó.";

    private static readonly BookingStatus[] Expected = [BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn];

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>Las unidades de hoy, con lo pendiente primero; <c>null</c> sin propiedad en la sesión.</summary>
    public async Task<CleaningBoard?> GetAsync(DateOnly? day = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;

        var today = day ?? Today;
        var readAt = clock.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);

        var checkIn = await db.Properties.AsNoTracking().Where(p => p.Id == propertyId).Select(p => p.CheckInTime).FirstOrDefaultAsync(ct);
        var units = await db.Units.AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status != UnitStatus.Inactive)
            .Select(u => new { u.Id, u.Name, Category = u.Category != null ? u.Category.Name : "", u.Status })
            .ToListAsync(ct);
        var blocks = await db.ManualBlocks.AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.ReleasedAtUtc == null && b.StartDate <= today && b.EndDate > today)
            .Select(b => b.UnitId)
            .ToListAsync(ct);
        var stays = (await db.Bookings.AsNoTracking()
                .Where(b => b.PropertyId == propertyId && Expected.Contains(b.Status) && b.CheckIn <= today && b.CheckOut >= today)
                .Select(b => new { b.Id, b.UnitId, b.Status, b.Adults, b.Children, b.CheckIn, b.CheckOut, b.CheckInTime, b.SpecialRequests })
                .ToListAsync(ct))
            .ToLookup(b => b.UnitId);
        var latest = await CleaningRecords.LatestAsync(db, propertyId, ct);
        var images = CabinArt.Assign(units.Select(u => u.Id));

        var rows = units.Select(u =>
        {
            var door = DoorRules.Resolve(today, today, u.Status == UnitStatus.Maintenance, blocks.Contains(u.Id),
                stays[u.Id].Select(b => new DoorStay(b.Id, "", "", b.Status, b.Adults, b.Children, b.CheckIn, b.CheckOut, 0m, false)));
            var stay = stays[u.Id].FirstOrDefault(b => b.Id == door.Stay?.BookingId);
            var record = latest.GetValueOrDefault(u.Id);
            var state = CleaningRules.State(door.State, record);
            var arrives = door.State is DoorState.Arriving or DoorState.Turnover;

            return new CleaningUnit(u.Id, u.Name, u.Category, images[u.Id], door.State, state,
                CleaningRules.Since(state, record, today, clock.LocalTimeZone),
                door.Stay?.People,
                arrives ? stay?.CheckInTime ?? checkIn : null,
                arrives ? null : door.Stay?.CheckOut,
                arrives && !string.IsNullOrWhiteSpace(stay?.SpecialRequests) ? stay.SpecialRequests.Trim() : null);
        });

        return new CleaningBoard(today, readAt, [.. rows.OrderBy(CleaningRules.Rank).ThenBy(u => u.Arrival ?? TimeOnly.MaxValue).ThenBy(u => u.Name.Length).ThenBy(u => u.Name)]);
    }

    /// <summary>La unidad de una reserva si aún no está lista, para avisar antes de registrar la llegada.</summary>
    public async Task<CleaningState> PendingAsync(Guid bookingId, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return CleaningState.None;

        await using var db = await factory.CreateDbContextAsync(ct);
        if (!await CleaningRecords.InUseAsync(db, propertyId, ct)) return CleaningState.None;

        var open = await db.UnitCleanings.AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.ReadyAtUtc == null && db.Bookings.Any(b => b.Id == bookingId && b.UnitId == c.UnitId))
            .Select(c => new { c.StartedAtUtc })
            .FirstOrDefaultAsync(ct);

        return open is null ? CleaningState.None : open.StartedAtUtc is null ? CleaningState.Dirty : CleaningState.InProgress;
    }

    /// <summary>Alguien empieza a limpiar la unidad.</summary>
    public async Task<CleaningChange> StartAsync(Guid unitId, CancellationToken ct = default)
    {
        await using var db = await OpenForWriteAsync(ct);
        var (unit, open) = await FindAsync(db, unitId, ct);
        if (open is null) throw new InvalidOperationException($"{unit.Name} ya estaba lista.");
        if (open.StartedAtUtc is not null) throw new InvalidOperationException($"Alguien ya está limpiando {unit.Name}.");

        open.StartedAtUtc = NotBefore(open.DirtyAtUtc);
        open.StartedByUserId = user.Id;
        return await SaveAsync(db, unit, open, CleaningAction.Started, ct);
    }

    /// <summary>La unidad queda lista, se haya marcado o no el inicio.</summary>
    public async Task<CleaningChange> FinishAsync(Guid unitId, CancellationToken ct = default)
    {
        await using var db = await OpenForWriteAsync(ct);
        var (unit, open) = await FindAsync(db, unitId, ct);
        if (open is null) throw new InvalidOperationException($"{unit.Name} ya estaba lista.");

        open.ReadyAtUtc = NotBefore(open.StartedAtUtc ?? open.DirtyAtUtc);
        open.ReadyByUserId = user.Id;
        return await SaveAsync(db, unit, open, CleaningAction.Finished, ct);
    }

    /// <summary>Una unidad lista vuelve a «Por limpiar».</summary>
    public async Task<CleaningChange> ReopenAsync(Guid unitId, CancellationToken ct = default)
    {
        await using var db = await OpenForWriteAsync(ct);
        var (unit, open) = await FindAsync(db, unitId, ct);
        if (open is not null) throw new InvalidOperationException($"{unit.Name} ya está pendiente de limpiar.");

        var row = new E.UnitCleaning { Id = Guid.CreateVersion7(), PropertyId = unit.PropertyId, UnitId = unit.Id, DirtyAtUtc = clock.GetUtcNow().UtcDateTime };
        db.UnitCleanings.Add(row);
        return await SaveAsync(db, unit, row, CleaningAction.Reopened, ct);
    }

    /// <summary>Deja la unidad como estaba antes del cambio, si nadie la tocó después.</summary>
    public async Task UndoAsync(CleaningChange change, CancellationToken ct = default)
    {
        await using var db = await OpenForWriteAsync(ct);
        var (unit, _) = await FindAsync(db, change.UnitId, ct);
        var row = await db.UnitCleanings.FirstOrDefaultAsync(c => c.Id == change.CleaningId && c.UnitId == change.UnitId, ct);
        if (row?.RowVersion is null || !row.RowVersion.SequenceEqual(change.Version)) throw new InvalidOperationException(Changed);

        switch (change.Action)
        {
            case CleaningAction.Started:
                row.StartedAtUtc = null;
                row.StartedByUserId = null;
                break;
            case CleaningAction.Finished:
                row.ReadyAtUtc = null;
                row.ReadyByUserId = null;
                break;
            default:
                db.UnitCleanings.Remove(row);
                break;
        }

        await SaveAsync(db, unit, row, change.Action, ct);
    }

    private async Task<AppDbContext> OpenForWriteAsync(CancellationToken ct)
    {
        await guard.RequireAsync(ModuleAccess.Cleaning);
        return await factory.CreateDbContextAsync(ct);
    }

    private async Task<(E.Unit Unit, E.UnitCleaning? Open)> FindAsync(AppDbContext db, Guid unitId, CancellationToken ct)
    {
        var unit = await db.Units.AsNoTracking().FirstOrDefaultAsync(u => u.Id == unitId && u.PropertyId == tenant.PropertyId && !u.IsDeleted, ct)
            ?? throw new InvalidOperationException("Esa unidad ya no existe.");
        return (unit, await db.UnitCleanings.FirstOrDefaultAsync(c => c.UnitId == unitId && c.ReadyAtUtc == null, ct));
    }

    private static async Task<CleaningChange> SaveAsync(AppDbContext db, E.Unit unit, E.UnitCleaning row, CleaningAction action, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsDuplicate(ex))
        {
            throw new InvalidOperationException(Changed);
        }

        return new CleaningChange(row.Id, unit.Id, unit.Name, action, row.RowVersion ?? []);
    }

    private DateTime NotBefore(DateTime floor) => clock.GetUtcNow().UtcDateTime is var now && now < floor ? floor : now;
}
