using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Agenda.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Agenda.Services;

/// <summary>
/// Las lecturas de participantes, en el contexto de quien las pide.
/// </summary>
internal static class SignupQueries
{
    /// <summary>Las reservas como las necesitan las reglas.</summary>
    public static IQueryable<SignupStay> Stays(AppDbContext db, IQueryable<E.Booking> bookings) =>
        bookings.Select(b => new SignupStay(
            b.Id,
            b.BookingCode,
            b.Guest == null ? "Sin nombre" : (b.Guest.FirstName + " " + b.Guest.LastName).Trim(),
            b.Unit == null ? "Unidad dada de baja" : b.Unit.Name,
            b.CheckIn,
            b.CheckOut,
            b.CheckInTime ?? db.Properties.Where(p => p.Id == b.PropertyId).Select(p => p.CheckInTime).First(),
            b.CheckOutTime ?? db.Properties.Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First(),
            b.Adults + b.Children,
            b.Status,
            b.PaidAmount > 0));

    /// <summary>Cuántas personas de cada reserva están ese día en otra actividad que se cruza.</summary>
    public static async Task<Dictionary<Guid, int>> BusyAsync(AppDbContext db, Guid activityId, ActivitySlot slot, CancellationToken ct)
    {
        var others = await db.ActivitySignups.AsNoTracking()
            .Where(s => s.ActivityId != activityId && s.Activity!.ActivityDate == slot.Date)
            .Select(s => new { s.BookingId, s.People, s.Activity!.StartTime, s.Activity.EndTime })
            .ToListAsync(ct);

        return others
            .Where(o => SignupRules.Overlap(slot.Start, slot.End, o.StartTime, o.EndTime))
            .GroupBy(o => o.BookingId)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.People));
    }

    /// <summary>
    /// Por qué no se puede cambiar una actividad con gente apuntada: el cupo no alcanza o el nuevo horario deja a alguien fuera.
    /// </summary>
    public static async Task<string?> ChangeProblemAsync(AppDbContext db, Guid activityId, ActivityDraft draft, CancellationToken ct)
    {
        var current = await db.ResortActivities.AsNoTracking().Where(a => a.Id == activityId)
            .Select(a => new ActivitySlot(a.ActivityDate, a.StartTime, a.EndTime)).FirstAsync(ct);
        var signups = await db.ActivitySignups.AsNoTracking()
            .Where(s => s.ActivityId == activityId && s.Booking!.Status != BookingStatus.Cancelled)
            .Select(s => new { s.BookingId, s.People })
            .ToDictionaryAsync(s => s.BookingId, s => s.People, ct);

        if (signups.Count == 0)
            return null;

        var taken = signups.Values.Sum();
        if (draft.Capacity is { } capacity && capacity < taken)
            return $"Ya hay {SignupRules.Count(taken)} en la actividad: el cupo no puede ser menor.";

        var slot = new ActivitySlot(draft.Date, draft.StartTime, draft.EndTime);
        if (slot == current)
            return null;

        var ids = signups.Keys.ToArray();
        var stays = await Stays(db, db.Bookings.AsNoTracking().Where(b => ids.Contains(b.Id))).ToListAsync(ct);
        var busy = await BusyAsync(db, activityId, slot, ct);

        foreach (var stay in stays.Where(s => SignupRules.Problem(s, current) is null))
        {
            var problem = SignupRules.Problem(stay, slot)
                ?? SignupRules.PeopleProblem(signups[stay.BookingId], stay, busy.GetValueOrDefault(stay.BookingId), null);

            if (problem is not null)
                return $"El cambio deja fuera a {stay.Guest} ({stay.Unit}). {problem} Quita antes su lugar o elige otro horario.";
        }

        return null;
    }
}
