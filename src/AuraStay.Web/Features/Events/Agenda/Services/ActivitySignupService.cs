using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Events.Agenda.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Agenda.Services;

/// <summary>
/// Quién va a cada actividad. Cada operación abre su propio contexto.
/// </summary>
public sealed class ActivitySignupService(IDbContextFactory<AppDbContext> dbFactory, IEditGuard guard, SessionUser session, TimeProvider clock)
{
    private const string Gone = "Esa actividad ya no existe.";

    /// <summary>Los participantes y las reservas de esas fechas, o <c>null</c> si la actividad ya no existe.</summary>
    public async Task<ActivityRoster?> RosterAsync(Guid activityId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (await FindAsync(db, activityId, ct) is not { } activity)
            return null;

        var slot = Slot(activity);
        var signups = await db.ActivitySignups.AsNoTracking().Where(s => s.ActivityId == activityId)
            .ToDictionaryAsync(s => s.BookingId, s => s.People, ct);
        var ids = signups.Keys.ToArray();

        var stays = await SignupQueries.Stays(db, db.Bookings.AsNoTracking().Where(b => ids.Contains(b.Id)
                || (b.CheckIn <= slot.Date && b.CheckOut >= slot.Date
                    && (b.Status == BookingStatus.CheckedIn || b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Pending))))
            .ToListAsync(ct);

        var busy = await SignupQueries.BusyAsync(db, activityId, slot, ct);
        var ordered = stays.OrderBy(s => s.Unit).ThenBy(s => s.Guest).ToList();

        return new ActivityRoster(
            [.. ordered.Where(s => signups.ContainsKey(s.BookingId))
                .Select(s => new SignupRow(s, signups[s.BookingId], busy.GetValueOrDefault(s.BookingId), SignupRules.Problem(s, slot)))],
            [.. ordered.Where(s => !signups.ContainsKey(s.BookingId)).Select(s =>
            {
                var free = Math.Max(0, s.People - busy.GetValueOrDefault(s.BookingId));
                return new SignupCandidate(s, free, SignupRules.Problem(s, slot) ?? (free == 0 ? "Ya están en otra actividad a esa hora." : null));
            })],
            activity.Capacity, Started(slot));
    }

    /// <summary>
    /// Apunta a una reserva o cambia cuántas personas van. Devuelve el motivo si no se puede.
    /// </summary>
    public async Task<string?> SetAsync(Guid activityId, Guid bookingId, int people, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (await FindAsync(db, activityId, ct) is not { } found)
            return Gone;

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Agenda(found.PropertyId), ct);

        if (await FindAsync(db, activityId, ct) is not { } activity)
            return Gone;

        var slot = Slot(activity);
        if (Started(slot))
            return "La actividad ya empezó: no se puede apuntar a nadie más.";

        var stay = await SignupQueries.Stays(db, db.Bookings.AsNoTracking().Where(b => b.Id == bookingId && b.PropertyId == activity.PropertyId))
            .FirstOrDefaultAsync(ct);

        if (stay is null)
            return "Esa reserva ya no existe.";

        if (SignupRules.Problem(stay, slot) is { } problem)
            return problem;

        var taken = await db.ActivitySignups
            .Where(s => s.ActivityId == activityId && s.BookingId != bookingId && s.Booking!.Status != BookingStatus.Cancelled)
            .SumAsync(s => s.People, ct);
        var busy = await SignupQueries.BusyAsync(db, activityId, slot, ct);
        int? left = activity.Capacity is { } capacity ? Math.Max(0, capacity - taken) : null;

        if (SignupRules.PeopleProblem(people, stay, busy.GetValueOrDefault(bookingId), left) is { } full)
            return full;

        var row = await db.ActivitySignups.FirstOrDefaultAsync(s => s.ActivityId == activityId && s.BookingId == bookingId, ct);
        if (row is null)
        {
            row = new E.ActivitySignup
            {
                Id = Guid.CreateVersion7(), PropertyId = activity.PropertyId, ActivityId = activityId, BookingId = bookingId,
                CreatedByUserId = session.Id, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
            };
            db.ActivitySignups.Add(row);
        }

        row.People = people;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    /// <summary>Quita a una reserva de la actividad.</summary>
    public async Task RemoveAsync(Guid activityId, Guid bookingId, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.ActivitySignups.Where(s => s.ActivityId == activityId && s.BookingId == bookingId).ExecuteDeleteAsync(ct);
    }

    private static Task<E.ResortActivity?> FindAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        db.ResortActivities.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);

    private static ActivitySlot Slot(E.ResortActivity a) => new(a.ActivityDate, a.StartTime, a.EndTime);

    private bool Started(ActivitySlot slot) => slot.Date.ToDateTime(slot.Start) <= clock.GetLocalNow().DateTime;
}
