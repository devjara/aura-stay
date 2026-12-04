using System.Data;
using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using Microsoft.EntityFrameworkCore;
using BookingStatus = AuraStay.Web.Features.Hospitality.Bookings.Models.BookingStatus;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Services;

/// <summary>
/// Las reservas de mesa contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye a <c>TableBookingMockService</c> con su misma API. Lee y escribe
/// <c>restaurant.RestaurantReservations</c>; los restaurantes salen de
/// <c>restaurant.Restaurants</c>, la misma tabla que edita la carta.
/// </para>
/// <para>
/// <b>El aislamiento va por el restaurante.</b> Las reservas de mesa no llevan
/// <c>PropertyId</c> (sección 8.3 de <c>staydatabase.md</c>): toda lectura se
/// une a <c>Restaurants</c>, que sí tiene filtro por propiedad, y nunca se
/// consulta la tabla suelta.
/// </para>
/// <para>
/// <b>El cupo se comprueba dentro de una transacción serializable.</b> Dos
/// hostess que reservan el último lugar del mismo turno a la vez no pueden
/// pasar las dos: la segunda espera a la primera y ya ve el turno lleno.
/// </para>
/// <para>
/// Leer pide <c>Restaurante · ver</c>; escribir, <c>Restaurante · editar</c>.
/// </para>
/// </remarks>
public sealed class TableBookingService(
    IDbContextFactory<AppDbContext> factory,
    IBookingStore bookings,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants)
{
    public const string NoEditMessage = "Tu perfil permite ver la agenda de mesas, pero no cambiarla.";

    private const string AuditModule = "restaurant";

    /// <summary>
    /// El día que la pantalla llama «hoy»: una sola lectura del reloj por
    /// servicio, para que una sesión abierta a medianoche no enseñe dos fechas.
    /// </summary>
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.Now);

    // ─────────────────────────────── lectura ───────────────────────────────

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

        if (filter.Period is { } period)
            rows = rows.Where(r => SlotPlan.PeriodAt(venues[r.VenueId], r.Slot) == period);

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
        var venues = await VenuesAsync();
        var day = await DayAsync(date);

        return [.. venues.Select(v => TableBookingRules.Occupancy(v, date, day))];
    }

    /// <summary>
    /// El cupo de cada horario de un restaurante en una fecha.
    /// </summary>
    /// <param name="excluding">
    /// La reserva que se está editando: subir un grupo de 4 a 5 no se compara
    /// contra un cupo que ya incluye a esos 4.
    /// </param>
    public async Task<IReadOnlyList<SlotCapacity>> SlotsAsync(Guid venueId, DateOnly date, Guid? excluding = null)
    {
        var venue = (await VenuesAsync()).FirstOrDefault(v => v.Id == venueId);

        if (venue is null)
            return [];

        var day = await DayAsync(date);
        return TableBookingRules.Slots(venue, date, day.Where(r => r.VenueId == venueId && r.Id != excluding));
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

    // ─────────────────────────────── escritura ──────────────────────────────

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

        await using var db = await factory.CreateDbContextAsync();

        var venue = (await MenuService.LoadVenuesAsync(db)).FirstOrDefault(v => v.Id == booking.VenueId && v.IsActive);

        if (venue is null)
            return "Ese restaurante ya no está activo.";

        if (SlotPlan.For(venue, booking.Date).All(s => s.Slot != booking.Slot))
            return $"{venue.Name} no abre a las {booking.Slot:HH\\:mm} el {booking.Date:dd/MM}.";

        // La estancia vinculada tiene que ser de esta propiedad: el filtro
        // global de reservas lo garantiza al buscarla.
        if (booking.BookingId is { } stayId && !await db.Bookings.AnyAsync(b => b.Id == stayId))
            return "Esa estancia ya no está en Reservaciones.";

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        // El cupo solo se comprueba si la reserva va a ocupar mesa: cancelar
        // una de un turno lleno tiene que poder guardarse.
        if (TableBookingRules.Occupies(booking.Status))
        {
            var taken = await db.RestaurantReservations
                .Where(r => r.RestaurantId == booking.VenueId
                            && r.ReservationDate == booking.Date
                            && r.TimeSlot == booking.Slot
                            && r.Id != booking.Id
                            && (r.Status == TableStatus.Pending || r.Status == TableStatus.Confirmed || r.Status == TableStatus.Seated))
                .SumAsync(r => (int?)r.PartySize) ?? 0;

            var remaining = Math.Max(0, venue.MaxCapacityPerSlot - taken);

            if (booking.PartySize > remaining)
                return remaining == 0
                    ? $"Las {booking.Slot:HH\\:mm} están llenas en {venue.Name}."
                    : $"Solo quedan {remaining} lugares a las {booking.Slot:HH\\:mm} en {venue.Name}.";
        }

        var row = await db.RestaurantReservations
            .Join(db.Restaurants, r => r.RestaurantId, v => v.Id, (r, _) => r)
            .FirstOrDefaultAsync(r => r.Id == booking.Id);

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
        row.Status = booking.Status;

        Audit(db, actor, $"{(created ? "Reservó" : "Editó la reserva de")} mesa en {venue.Name} · {booking.Date:dd/MM} {booking.Slot:HH\\:mm} · {booking.PartySize} pers.");

        try
        {
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return null;
        }
        catch (DbUpdateException)
        {
            return "Otra persona estaba reservando ese mismo turno. Vuelve a intentarlo.";
        }
    }

    /// <summary>
    /// Mueve una reserva de estado desde los botones de un clic.
    /// </summary>
    /// <remarks>
    /// No comprueba cupo: sentar a quien ya estaba confirmado no añade
    /// comensales, y cancelar solo libera.
    /// </remarks>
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

        row.Status = target;
        Audit(db, actor, $"Mesa de {row.GuestName} ({row.ReservationDate:dd/MM} {row.TimeSlot:HH\\:mm}) pasó a «{target.Label()}»");

        await db.SaveChangesAsync();
        return null;
    }

    // ─────────────────────────────── apoyo ───────────────────────────────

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
                where r.ReservationDate == date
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
