using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;
using BookingStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Services;

/// <summary>
/// Las reservas de mesa contra SQL Server.
/// </summary>
public sealed class TableBookingService(
    IDbContextFactory<AppDbContext> factory,
    IBookingStore bookings,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    IStaffAlerts alerts)
{
    /// <summary>El aviso que recibe el equipo del restaurante con cada reserva nueva.</summary>
    public const string CreatedEvent = "restaurant.reservation_created";

    public const string NoEditMessage = "Tu perfil permite ver la agenda de mesas, pero no cambiarla.";

    private const string AuditModule = "restaurant";

    /// <summary>Los minutos que se dan para llenar la ventana antes de rechazar una hora que acaba de pasar.</summary>
    private static readonly TimeSpan ArrivalGrace = TimeSpan.FromMinutes(5);

    /// <summary>
    /// El día que la pantalla llama «hoy»: una sola lectura del reloj por
    /// servicio, para que una sesión abierta a medianoche no enseñe dos fechas.
    /// </summary>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>La hora que es, si la fecha es hoy.</summary>
    private static TimeOnly? ClockOn(DateOnly date) =>
        DateTime.Now is var now && DateOnly.FromDateTime(now) == date ? TimeOnly.FromDateTime(now) : null;

    /// <summary>Los restaurantes activos: en uno apagado no se sienta a nadie.</summary>
    public async Task<IReadOnlyList<Venue>> VenuesAsync()
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        return [.. (await MenuService.LoadVenuesAsync(db)).Where(v => v.IsActive)];
    }

    /// <summary>Las reservas del día que pasan el filtro, en orden de servicio.</summary>
    public async Task<IReadOnlyList<TableBooking>> QueryAsync(TableBookingFilter filter)
    {
        var venues = (await VenuesAsync()).ToDictionary(v => v.Id);
        var day = await DayAsync(filter.Date);
        var term = filter.Search?.Trim();

        IEnumerable<TableBooking> rows = day.Where(r => venues.ContainsKey(r.VenueId) && filter.Matches(r.Status));

        if (filter.VenueId is { } venueId)
            rows = rows.Where(r => r.VenueId == venueId);

        if (filter.ServiceId is { } service)
            rows = rows.Where(r => SlotPlan.ServiceAt(venues[r.VenueId], r.Slot)?.Id == service);

        if (!string.IsNullOrWhiteSpace(term))
            rows = rows.Where(r => TableBookingRules.Matches(r, term));

        return
        [
            .. rows
                .OrderBy(r => r.Slot)
                .ThenBy(r => venues[r.VenueId].Name)
                .ThenBy(r => r.GuestName)
        ];
    }

    /// <summary>Los indicadores del día entero, sin filtrar.</summary>
    public async Task<TableKpis> KpisAsync(DateOnly date)
    {
        await RequireViewAsync();
        return TableBookingRules.Kpis(await DayAsync(date));
    }

    /// <summary>La ocupación de cada restaurante en la fecha.</summary>
    public async Task<IReadOnlyList<VenueOccupancy>> OccupancyAsync(DateOnly date)
    {
        await RequireViewAsync();
        await using var db = await factory.CreateDbContextAsync();
        var catalog = await MenuService.LoadVenuesAsync(db);
        var day = await DayAsync(date);

        return [.. catalog.Where(v => v.IsActive).Select(v => TableBookingRules.Occupancy(v, VenueLook.Of(v, catalog), date, day, ClockOn(date)))];
    }

    /// <summary>
    /// El cupo de cada horario de un restaurante en una fecha.
    /// </summary>
    public async Task<IReadOnlyList<SlotCapacity>> SlotsAsync(Guid venueId, DateOnly date, Guid? excluding = null)
    {
        var venue = (await VenuesAsync()).FirstOrDefault(v => v.Id == venueId);

        if (venue is null)
            return [];

        var day = await DayAsync(date);
        return TableBookingRules.Slots(venue, date, day.Where(r => r.VenueId == venueId && r.Id != excluding), ClockOn(date));
    }

    /// <summary>Las estancias en curso en la fecha, para el desplegable.</summary>
    public async Task<IReadOnlyList<StayOption>> StaysAsync(DateOnly date)
    {
        await RequireViewAsync();

        var all = await bookings.QueryAsync(new BookingFilter
        {
            Preset = DateRangePreset.Custom,
            CustomFrom = date.AddMonths(-2),
            CustomTo = date.AddMonths(2)
        });

        return
        [
            .. all
                .Where(b => b.Status is BookingStatus.Confirmed or BookingStatus.CheckedIn)
                .Where(b => b.CheckIn <= date && b.CheckOut >= date)
                .OrderBy(b => b.GuestName)
                .Select(b => new StayOption(b.Id, b.Code, b.GuestName, b.UnitName, b.GuestEmail, b.GuestPhone))
        ];
    }

    /// <summary>Da de alta o actualiza una reserva. Devuelve el error, o <c>null</c>.</summary>
    public async Task<string?> SaveAsync(TableBooking booking)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        var name = booking.GuestName?.Trim() ?? "";

        if (name.Length == 0)
            return "La reserva necesita un nombre a quien buscar en la puerta.";

        if (booking.PartySize < 1)
            return "Una mesa es de al menos una persona.";

        if ((TableBookingRules.ValidatePhone(booking.GuestPhone) ?? TableBookingRules.ValidateEmail(booking.GuestEmail)) is { } contactError)
            return contactError;

        await using var db = await factory.CreateDbContextAsync();

        var venue = (await MenuService.LoadVenuesAsync(db)).FirstOrDefault(v => v.Id == booking.VenueId && v.IsActive);

        if (venue is null)
            return "Ese restaurante ya no está activo.";

        if (booking.BookingId is { } stayId && !await db.Bookings.AnyAsync(b => b.Id == stayId))
            return "Esa estancia ya no está en Reservaciones.";

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Seats(booking.VenueId, booking.Date));

        var row = await db.RestaurantReservations
            .Join(db.Restaurants, r => r.RestaurantId, v => v.Id, (r, _) => r)
            .FirstOrDefaultAsync(r => r.Id == booking.Id);

        if (TableBookingRules.ValidateDate(booking.Date, Today, row?.ReservationDate) is { } dateError)
            return dateError;

        var original = row is null ? null : new ArrivalPoint(row.RestaurantId, row.ReservationDate, row.TimeSlot);

        if (TableBookingRules.ValidateTime(venue, booking.Date, booking.Slot, DateTime.Now - ArrivalGrace, original) is { } timeError)
            return timeError;

        var hours = SlotPlan.For(venue, booking.Date).Select(s => s.Slot).ToList();

        if (TableBookingRules.Occupies(booking.Status) && SlotPlan.SlotOf(hours, booking.Slot) is { } seating)
        {
            var seated = await db.RestaurantReservations
                .Where(r => r.RestaurantId == booking.VenueId
                            && r.ReservationDate == booking.Date
                            && r.Id != booking.Id
                            && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed || r.Status == TableStatus.Seated))
                .Select(r => new { r.TimeSlot, r.PartySize, r.Status })
                .ToListAsync();
            var now = ClockOn(booking.Date);
            var taken = seated.Where(r => SlotPlan.SlotOf(hours, r.TimeSlot) == seating || SlotPlan.StaysInto(hours, seating, r.TimeSlot, r.Status, now)).Sum(r => r.PartySize);

            var remaining = Math.Max(0, venue.MaxCapacityPerSlot - taken);

            if (booking.PartySize > remaining)
                return remaining == 0
                    ? $"Las {booking.Slot:HH\\:mm} están llenas en {venue.Name}."
                    : $"Solo quedan {remaining} lugares a las {booking.Slot:HH\\:mm} en {venue.Name}.";
        }

        var created = row is null;

        if (row is null)
        {
            row = new E.RestaurantReservation { Id = Guid.CreateVersion7(), CreatedAtUtc = DateTime.UtcNow };
            db.RestaurantReservations.Add(row);
        }

        row.RestaurantId = booking.VenueId;
        row.BookingId = booking.BookingId;
        row.ReservationDate = booking.Date;
        row.TimeSlot = booking.Slot;
        row.PartySize = booking.PartySize;
        row.GuestName = name;
        row.GuestEmail = Blank(booking.GuestEmail);
        row.GuestPhone = Blank(booking.GuestPhone);
        row.DietaryNotes = Blank(booking.DietaryNotes);
        row.Status = row.Status == TableStatus.Released ? TableStatus.Released : booking.Status;

        Audit(db, actor, $"{(created ? "Reservó" : "Editó la reserva de")} mesa en {venue.Name} · {booking.Date:dd/MM} {booking.Slot:HH\\:mm} · {booking.PartySize} pers.");

        try
        {
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (Exception ex) when (SqlConflicts.IsRace(ex))
        {
            return "Otra persona estaba reservando ese mismo turno. Vuelve a intentarlo.";
        }

        if (created && TableBookingRules.Occupies(row.Status))
            await alerts.RaiseAsync(actor.PropertyId, AlertFor(row, venue.Name));

        return null;
    }

    /// <summary>
    /// Lo que lee el equipo: quién, cuántos, cuándo y dónde. De la dieta solo avisa que hay notas.
    /// </summary>
    public static StaffAlert AlertFor(E.RestaurantReservation row, string venue)
    {
        var people = row.PartySize == 1 ? "1 persona" : $"{row.PartySize} personas";
        var diet = row.DietaryNotes is null ? "" : " Trae notas de dieta o alergias.";

        return new(CreatedEvent, "Nueva reserva de mesa",
            $"{row.GuestName}, {people}, el {row.ReservationDate:dd/MM} a las {row.TimeSlot:HH\\:mm} en {venue}.{diet}",
            null, row.Id,
            new { guestName = row.GuestName, partySize = row.PartySize, date = row.ReservationDate.ToString("yyyy-MM-dd"), time = row.TimeSlot.ToString("HH\\:mm"), restaurant = venue });
    }

    /// <summary>
    /// Mueve una reserva de estado desde los botones de un clic.
    /// </summary>
    public async Task<string?> TransitionAsync(Guid id, TableStatus target)
    {
        if (await ActorAsync() is not { } actor)
            return NoEditMessage;

        await using var db = await factory.CreateDbContextAsync();

        var row = await db.RestaurantReservations
            .Join(db.Restaurants, r => r.RestaurantId, v => v.Id, (r, _) => r)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (row is null)
            return "Esa reserva ya no está en la agenda.";

        if (row.Status == TableStatus.Released)
            return "Esa mesa ya se pagó y quedó libre: su reserva no cambia.";

        if (target == TableStatus.Seated && row.ReservationDate == Today
            && (await MenuService.LoadVenuesAsync(db)).FirstOrDefault(v => v.Id == row.RestaurantId) is { } venue
            && SeatingRoom.ClosedReason(venue, DateTime.Now) is { } closed)
            return $"{closed} No se puede sentar.";

        row.Status = target;
        Audit(db, actor, $"Mesa de {row.GuestName} ({row.ReservationDate:dd/MM} {row.TimeSlot:HH\\:mm}) pasó a «{target.Label()}»");

        await db.SaveChangesAsync();
        return null;
    }

    /// <summary>
    /// Las reservas de mesa de un día en los restaurantes de la propiedad, con
    /// el código y la unidad de la estancia vinculada.
    /// </summary>
    private async Task<IReadOnlyList<TableBooking>> DayAsync(DateOnly date)
    {
        await using var db = await factory.CreateDbContextAsync();

        var rows = await (
                from r in db.RestaurantReservations.AsNoTracking()
                join v in db.Restaurants.AsNoTracking() on r.RestaurantId equals v.Id
                where r.ReservationDate == date && r.Status != TableStatus.Waiting && r.JoinedIntoId == null
                join b in db.Bookings.AsNoTracking() on r.BookingId equals b.Id into stays
                from b in stays.DefaultIfEmpty()
                join u in db.Units.AsNoTracking() on b.UnitId equals u.Id into units
                from u in units.DefaultIfEmpty()
                select new { Row = r, StayCode = b == null ? null : b.BookingCode, UnitName = u == null ? null : u.Name })
            .ToListAsync();

        return
        [
            .. rows.Select(x => new TableBooking(
                x.Row.Id, x.Row.RestaurantId, x.Row.ReservationDate, x.Row.TimeSlot, x.Row.PartySize,
                x.Row.GuestName, x.Row.GuestEmail, x.Row.GuestPhone, x.Row.DietaryNotes, x.Row.Status,
                x.Row.CreatedAtUtc, x.Row.BookingId, x.StayCode, x.UnitName))
        ];
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Audit(AppDbContext db, Actor actor, string action) =>
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = actor.PropertyId,
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorRole = actor.Role,
            Module = AuditModule,
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = DateTime.UtcNow
        });

    private async Task RequireViewAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Restaurant, AccessLevel.View))
            throw new InvalidOperationException("Tu perfil no permite ver la agenda de mesas.");
    }

    private async Task<Actor?> ActorAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Restaurant, AccessLevel.Edit))
            return null;

        if (session.Id is not { } id || tenant.PropertyId is not { } propertyId)
            return null;

        return new Actor(propertyId, id, string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
            user.FindFirstValue(ClaimTypes.Role) ?? "");
    }

    private sealed record Actor(Guid PropertyId, Guid UserId, string Name, string Role);
}
