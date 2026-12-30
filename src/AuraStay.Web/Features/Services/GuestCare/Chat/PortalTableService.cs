using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Live;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Las mesas que el huésped reserva, cambia o cancela desde el portal, con el mismo cupo que usa el restaurante.
/// </summary>
public sealed class PortalTableService(IDbContextFactory<AppDbContext> dbFactory, GuestPortalService portal, PublicMenuReader menus,
    IStaffAlerts alerts, LiveFeed live, TimeProvider clock)
{
    /// <summary>El aviso al equipo cuando un huésped cambia o cancela su mesa.</summary>
    public const string ChangedEvent = "restaurant.reservation_changed";

    private const string Gone = "Esa mesa ya no se puede cambiar desde aquí. Escribe a recepción.";
    private static readonly TimeSpan KeptAfterTime = TimeSpan.FromHours(2);

    private DateTime Now => clock.GetLocalNow().DateTime;

    /// <summary>Las mesas de la estancia que siguen por delante o en curso.</summary>
    public async Task<IReadOnlyList<PortalTable>> GetAsync(PortalSession session, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        var now = Now;
        var today = DateOnly.FromDateTime(now);
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var rows = await TablesOf(db, session.PropertyId, stay.Id)
            .Where(r => r.ReservationDate >= today)
            .Join(db.Restaurants.IgnoreQueryFilters(), r => r.RestaurantId, v => v.Id, (r, v) => new { Row = r, v.Name })
            .OrderBy(x => x.Row.ReservationDate).ThenBy(x => x.Row.TimeSlot)
            .AsNoTracking()
            .ToListAsync(ct);

        return
        [
            .. rows.Select(x => new PortalTable(x.Row.Id, x.Row.RestaurantId, x.Name, x.Row.ReservationDate, x.Row.TimeSlot, x.Row.PartySize, x.Row.DietaryNotes, x.Row.Status))
                .Where(t => t.Status == TableStatus.Seated || t.Date.ToDateTime(t.Time) + KeptAfterTime > now)
        ];
    }

    /// <summary>Las horas de un día con lugar para el grupo. La mesa que se está cambiando no se cuenta.</summary>
    public async Task<IReadOnlyList<PortalMeal>> MealsAsync(PortalSession session, Guid venueId, DateOnly date, int people, Guid? editing = null, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        var now = Now;

        if (!IsWithin(stay, date, now) || await VenueAsync(session, venueId, ct) is not { } venue)
            return [];

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var mine = editing is { } id ? await TablesOf(db, session.PropertyId, stay.Id).AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct) : null;
        var slots = await SlotsAsync(db, venue, date, mine?.Id, now, ct);
        return PortalTableRules.Meals(venue, date, slots, people, now, mine is not null && mine.RestaurantId == venueId && mine.ReservationDate == date ? mine.TimeSlot : null);
    }

    /// <summary>Reserva la mesa, o la cambia si el id ya es de esta estancia. Queda confirmada al momento.</summary>
    public async Task SaveAsync(PortalSession session, PortalTableRequest request, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        var now = Now;

        if (request.People < 1) throw new InvalidOperationException("Dinos cuántas personas son.");
        if (request.People > PortalTableRules.MaxPeople) throw new InvalidOperationException($"Para más de {PortalTableRules.MaxPeople} personas, escribe a recepción.");
        if (!IsWithin(stay, request.Date, now)) throw new InvalidOperationException("Elige un día de tu estancia.");

        var venue = await VenueAsync(session, request.VenueId, ct) ?? throw new InvalidOperationException("Ese restaurante ya no recibe reservas.");
        var notes = InputSanitizer.Text(request.Notes, PortalTableRules.MaxNotes);
        var wanted = $"{request.Date:dd/MM} a las {request.Time:HH\\:mm}, {PortalTableRules.People(request.People)}";
        StaffAlert alert;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using (var tx = await DbLocks.BeginAsync(db, DbLocks.StayTables(stay.Id), ct))
        {
            await DbLocks.AcquireAsync(db, DbLocks.Seats(venue.Id, request.Date), ct);

            var row = await db.RestaurantReservations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.Id, ct);

            if (row is not null && (row.BookingId != stay.Id || row.RestaurantId != venue.Id || row.Status is not (TableStatus.Pending or TableStatus.Confirmed)))
                throw new InvalidOperationException(Gone);
            if (row is not null && (row.ReservationDate, row.TimeSlot, row.PartySize, row.DietaryNotes) == (request.Date, request.Time, request.People, notes))
                return;
            if (row is not null && row.ReservationDate.ToDateTime(row.TimeSlot) <= now)
                throw new InvalidOperationException(Gone);

            var original = row is null ? null : new ArrivalPoint(row.RestaurantId, row.ReservationDate, row.TimeSlot);
            if (TableBookingRules.ValidateTime(venue, request.Date, request.Time, now, original) is { } timeError)
                throw new InvalidOperationException(timeError);

            var sameDay = await TablesOf(db, session.PropertyId, stay.Id).AsNoTracking()
                .Where(r => r.ReservationDate == request.Date && r.Id != request.Id)
                .Select(r => r.TimeSlot)
                .ToListAsync(ct);
            if (sameDay.Where(t => PortalTableRules.Clash(t, request.Time)).Select(t => (TimeOnly?)t).FirstOrDefault() is { } taken)
                throw new InvalidOperationException($"Ya tienes una mesa ese día a las {taken:HH\\:mm}. Puedes cambiarla desde Inicio.");

            var slots = await SlotsAsync(db, venue, request.Date, request.Id, now, ct);
            if (SlotPlan.SlotOf(slots.Select(s => s.Slot), request.Time) is { } seating && slots.First(s => s.Slot == seating).Remaining < request.People)
                throw new InvalidOperationException("Esa hora se acaba de llenar. Elige otra, por favor.");

            if (row is null)
            {
                var guest = await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == stay.Id)
                    .Select(b => b.Guest == null ? null : new { b.Guest.FirstName, b.Guest.LastName, b.Guest.Email, b.Guest.PhoneNational })
                    .SingleAsync(ct);
                var name = $"{guest?.FirstName} {guest?.LastName}".Trim();
                var created = new E.RestaurantReservation
                {
                    Id = request.Id, RestaurantId = venue.Id, BookingId = stay.Id,
                    ReservationDate = request.Date, TimeSlot = request.Time, PartySize = request.People,
                    GuestName = InputSanitizer.Text(name.Length > 0 ? name : $"Huésped de {stay.Unit}", 150)!,
                    GuestEmail = Blank(guest?.Email), GuestPhone = Blank(guest?.PhoneNational),
                    DietaryNotes = notes, Status = TableStatus.Confirmed, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
                };
                db.RestaurantReservations.Add(created);
                Audit(db, session, $"Reservó mesa desde el portal en {venue.Name} · {wanted}");
                alert = TableBookingService.AlertFor(created, venue.Name);
            }
            else
            {
                var changed = await Open(db, row.Id, stay.Id).ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.ReservationDate, request.Date)
                    .SetProperty(r => r.TimeSlot, request.Time)
                    .SetProperty(r => r.TableSizes, r => r.PartySize == request.People ? r.TableSizes : null)
                    .SetProperty(r => r.PartySize, request.People)
                    .SetProperty(r => r.DietaryNotes, notes), ct);
                if (changed == 0) throw new InvalidOperationException(Gone);

                Audit(db, session, $"Cambió su mesa desde el portal en {venue.Name} · {wanted}");
                alert = ChangeAlert(row, venue.Name, "changed", "Un huésped cambió su mesa",
                    $"{row.GuestName} pasa del {row.ReservationDate:dd/MM} a las {row.TimeSlot:HH\\:mm}, {PortalTableRules.People(row.PartySize)}, al {wanted}, en {venue.Name}.{(notes is null ? "" : " Trae notas de dieta o alergias.")}",
                    request.Date, request.Time, request.People);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await TellAsync(session.PropertyId, alert);
    }

    /// <summary>Cancela una mesa de la estancia y libera su lugar.</summary>
    public async Task CancelAsync(PortalSession session, Guid id, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        E.RestaurantReservation row;
        string venue;

        await using (var tx = await DbLocks.BeginAsync(db, DbLocks.StayTables(stay.Id), ct))
        {
            var found = await db.RestaurantReservations.IgnoreQueryFilters().AsNoTracking()
                .Where(r => r.Id == id && r.BookingId == stay.Id)
                .Join(db.Restaurants.IgnoreQueryFilters().Where(v => v.PropertyId == session.PropertyId), r => r.RestaurantId, v => v.Id, (r, v) => new { Row = r, v.Name })
                .FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException(Gone);
            (row, venue) = (found.Row, found.Name);

            if (row.Status == TableStatus.Cancelled) return;
            if (row.ReservationDate.ToDateTime(row.TimeSlot) <= Now
                || await Open(db, id, stay.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, TableStatus.Cancelled), ct) == 0)
                throw new InvalidOperationException(Gone);

            Audit(db, session, $"Canceló su mesa desde el portal en {venue} · {row.ReservationDate:dd/MM} a las {row.TimeSlot:HH\\:mm}");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await TellAsync(session.PropertyId, ChangeAlert(row, venue, "cancelled", "Un huésped canceló su mesa",
            $"{row.GuestName}, {PortalTableRules.People(row.PartySize)}, ya no viene el {row.ReservationDate:dd/MM} a las {row.TimeSlot:HH\\:mm} a {venue}. Su lugar quedó libre.",
            row.ReservationDate, row.TimeSlot, row.PartySize));
    }

    private async Task TellAsync(Guid propertyId, StaffAlert alert)
    {
        live.Publish(propertyId, LiveFeed.Tables);
        await alerts.RaiseAsync(propertyId, alert);
    }

    private static StaffAlert ChangeAlert(E.RestaurantReservation row, string venue, string change, string title, string message, DateOnly date, TimeOnly time, int people) =>
        new(ChangedEvent, title, message, null, row.Id,
            new { change, guestName = row.GuestName, partySize = people, date = date.ToString("yyyy-MM-dd"), time = time.ToString("HH\\:mm"), restaurant = venue }, Repeats: true);

    private static bool IsWithin(InHouseStay stay, DateOnly date, DateTime now) =>
        date >= DateOnly.FromDateTime(now) && date >= stay.Arrival && date <= stay.Departure;

    private async Task<Venue?> VenueAsync(PortalSession session, Guid venueId, CancellationToken ct) =>
        (await menus.VenuesAsync(session.PropertyId, ct)).FirstOrDefault(v => v.Id == venueId);

    private static async Task<IReadOnlyList<SlotCapacity>> SlotsAsync(AppDbContext db, Venue venue, DateOnly date, Guid? excluding, DateTime now, CancellationToken ct)
    {
        var day = await db.RestaurantReservations.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.RestaurantId == venue.Id && r.ReservationDate == date && r.Id != excluding
                && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed || r.Status == TableStatus.Seated))
            .Select(r => new { r.Id, r.TimeSlot, r.PartySize, r.Status })
            .ToListAsync(ct);

        return TableBookingRules.Slots(venue, date,
            day.Select(r => new TableBooking(r.Id, venue.Id, date, r.TimeSlot, r.PartySize, "", null, null, null, r.Status, default)),
            DateOnly.FromDateTime(now) == date ? TimeOnly.FromDateTime(now) : null);
    }

    private static IQueryable<E.RestaurantReservation> TablesOf(AppDbContext db, Guid propertyId, Guid stayId) =>
        db.RestaurantReservations.IgnoreQueryFilters()
            .Where(r => r.BookingId == stayId && db.Restaurants.IgnoreQueryFilters().Any(v => v.Id == r.RestaurantId && v.PropertyId == propertyId)
                && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed || r.Status == TableStatus.Seated));

    private static IQueryable<E.RestaurantReservation> Open(AppDbContext db, Guid id, Guid stayId) =>
        db.RestaurantReservations.IgnoreQueryFilters()
            .Where(r => r.Id == id && r.BookingId == stayId && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed));

    private void Audit(AppDbContext db, PortalSession session, string action) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(), PropertyId = session.PropertyId,
            ActorName = InputSanitizer.Text($"{session.GuestName} ({session.UnitName})", 100) ?? "Huésped", ActorRole = "Huésped",
            Module = "restaurant", Action = action.Length > 500 ? action[..500] : action, AtUtc = clock.GetUtcNow().UtcDateTime
        });

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
