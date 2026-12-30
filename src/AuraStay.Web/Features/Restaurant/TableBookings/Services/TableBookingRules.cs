using System.ComponentModel.DataAnnotations;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Services;

/// <summary>Dónde y cuándo llega una mesa.</summary>
public sealed record ArrivalPoint(Guid VenueId, DateOnly Date, TimeOnly Time);

/// <summary>
/// Las cuentas de la agenda de mesas que no dependen de la base.
/// </summary>
public static class TableBookingRules
{
    /// <summary>Las altas parten de hoy; una reserva histórica puede corregirse desde su fecha original.</summary>
    public static DateOnly FirstReservableDate(DateOnly today, DateOnly? originalDate = null) =>
        originalDate is { } original && original < today ? original : today;

    /// <summary>Comprueba el mismo límite que utiliza el calendario del formulario.</summary>
    public static string? ValidateDate(DateOnly date, DateOnly today, DateOnly? originalDate = null) =>
        date < FirstReservableDate(today, originalDate)
            ? $"La fecha debe ser el {FirstReservableDate(today, originalDate):dd/MM/yyyy} o posterior."
            : null;

    /// <summary>
    /// La hora de llegada cae dentro de un servicio y no ha pasado. La que ya tenía la reserva se respeta.
    /// </summary>
    public static string? ValidateTime(Venue venue, DateOnly date, TimeOnly time, DateTime now, ArrivalPoint? original = null)
    {
        if (original == new ArrivalPoint(venue.Id, date, time))
            return null;

        var windows = SlotPlan.WindowsFor(venue, date);

        if (windows.Count == 0)
            return $"{venue.Name} no abre el {WeekDays.Name(date.DayOfWeek)} {date:dd/MM}.";

        if (!windows.Any(w => w.Contains(time)))
            return $"{venue.Name} recibe {string.Join(" y ", windows.Select(w => $"de {w.First:HH\\:mm} a {w.Last:HH\\:mm}"))}.";

        return original?.Date != date && date == DateOnly.FromDateTime(now) && date.ToDateTime(time) < now
            ? "Esa hora ya pasó."
            : null;
    }

    /// <summary>El teléfono es opcional; si se escribe, tiene que servir para llamar.</summary>
    public static string? ValidatePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) || InputSanitizer.Digits(phone).Length is >= 7 and <= 15
            ? null
            : "Revisa el teléfono: lleva de 7 a 15 números.";

    /// <summary>El correo es opcional; si se escribe, tiene que estar completo.</summary>
    public static string? ValidateEmail(string? email) =>
        string.IsNullOrWhiteSpace(email)
        || (EmailRule.IsValid(email.Trim()) && !email.Trim().Contains(' ') && email[email.IndexOf('@')..].TrimEnd().TrimEnd('.').Contains('.'))
            ? null
            : "Revisa el correo: debe ser como cliente@ejemplo.com.";

    private static readonly EmailAddressAttribute EmailRule = new();

    /// <summary>Las bajas no ocupan cupo; una mesa activa necesita sitio para todos sus comensales.</summary>
    public static bool Fits(SlotCapacity slot, int partySize, TableStatus status) =>
        partySize >= 1 && (!Occupies(status) || partySize <= slot.Remaining);

    /// <summary>
    /// Ocupa cupo: una cancelación o un no-show liberan la mesa. Si contaran,
    /// el aforo diría «lleno» con medio comedor vacío.
    /// </summary>
    public static bool Occupies(TableStatus status) =>
        status is TableStatus.Pending or TableStatus.Confirmed or TableStatus.Seated;

    /// <summary>
    /// Busca por nombre, teléfono, correo, notas y <b>código de alojamiento</b>:
    /// «soy el de la AUR-2026-0087» es más frecuente que deletrear el apellido.
    /// </summary>
    public static bool Matches(TableBooking r, string term) =>
        r.GuestName.Contains(term, StringComparison.OrdinalIgnoreCase)
        || (r.GuestPhone?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.GuestEmail?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.StayCode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || (r.DietaryNotes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>Los indicadores del día entero.</summary>
    public static TableKpis Kpis(IReadOnlyList<TableBooking> day)
    {
        var active = day.Where(r => r.IsActive).ToList();
        var seated = day.Where(r => r.Status == TableStatus.Seated).ToList();

        return new TableKpis(
            GuestsToday: day.Where(r => r.IsActive || r.Status == TableStatus.Released).Sum(r => r.PartySize),
            ActiveBookings: active.Count,
            PendingBookings: day.Count(r => r.Status == TableStatus.Pending),
            SeatedTables: seated.Count,
            SeatedGuests: seated.Sum(r => r.PartySize),

            DietaryAlerts: active.Count(r => r.HasDietaryNotes));
    }

    /// <summary>El cupo de cada horario de un restaurante en una fecha. <paramref name="now"/> es la hora que es, o <c>null</c> si la fecha no es hoy.</summary>
    public static IReadOnlyList<SlotCapacity> Slots(Venue venue, DateOnly date, IEnumerable<TableBooking> venueDay, TimeOnly? now)
    {
        var plan = SlotPlan.For(venue, date);
        var hours = plan.Select(s => s.Slot).ToList();
        var active = venueDay.Where(r => r.IsActive).ToList();
        var taken = active.ToLookup(r => SlotPlan.SlotOf(hours, r.Slot), r => r.PartySize);
        int StayingAt(TimeOnly seating) => active.Where(r => SlotPlan.StaysInto(hours, seating, r.Slot, r.Status, now)).Sum(r => r.PartySize);

        return
        [
            .. plan.Select(s => (Seating: s, Staying: StayingAt(s.Slot))).Select(s => new SlotCapacity(
                s.Seating.Slot,
                s.Seating.Service,
                taken[s.Seating.Slot].Sum() + s.Staying,
                venue.MaxCapacityPerSlot,
                s.Staying))
        ];
    }

    /// <summary>La tarjeta de ocupación de un restaurante en una fecha.</summary>
    public static VenueOccupancy Occupancy(Venue venue, VenueLook look, DateOnly date, IReadOnlyList<TableBooking> day, TimeOnly? now)
    {
        var mine = day.Where(r => r.VenueId == venue.Id).ToList();
        var slots = Slots(venue, date, mine, now);
        var active = mine.Where(r => r.IsActive).ToList();

        return new VenueOccupancy(
            venue.Id,
            venue.Name,
            venue.CuisineType,
            look,
            active.Sum(r => r.PartySize),
            active.Count,
            slots,
            slots.Count == 0 ? NextOpeningOf(venue, date) : null);
    }

    /// <summary>
    /// El primer día y hora, en la semana siguiente, en que un restaurante
    /// cerrado vuelve a abrir; <c>null</c> si no abre en toda la semana.
    /// </summary>
    public static DateTime? NextOpeningOf(Venue venue, DateOnly from)
    {
        for (var ahead = 1; ahead <= 7; ahead++)
        {
            var day = from.AddDays(ahead);
            var slots = SlotPlan.For(venue, day);

            if (slots.Count > 0)
                return day.ToDateTime(slots[0].Slot);
        }

        return null;
    }
}
