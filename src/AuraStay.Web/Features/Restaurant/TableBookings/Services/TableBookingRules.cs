using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Services;

/// <summary>
/// Las cuentas de la agenda de mesas que no dependen de la base.
/// </summary>
/// <remarks>
/// Son las de <c>TableBookingMockService</c>, sacadas a funciones puras: el
/// servicio SQL las aplica sobre las filas del día y las pruebas las usan sin
/// base.
/// </remarks>
public static class TableBookingRules
{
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
            GuestsToday: active.Sum(r => r.PartySize),
            ActiveBookings: active.Count,
            PendingBookings: day.Count(r => r.Status == TableStatus.Pending),
            SeatedTables: seated.Count,
            SeatedGuests: seated.Sum(r => r.PartySize),

            // Solo las activas: avisar a cocina de una alergia de alguien que
            // canceló es ruido.
            DietaryAlerts: active.Count(r => r.HasDietaryNotes));
    }

    /// <summary>El cupo de cada horario de un restaurante en una fecha.</summary>
    public static IReadOnlyList<SlotCapacity> Slots(Venue venue, DateOnly date, IEnumerable<TableBooking> venueDay)
    {
        var taken = venueDay.Where(r => r.IsActive).ToList();

        return
        [
            .. SlotPlan.For(venue, date).Select(s => new SlotCapacity(
                s.Slot,
                s.Period,
                taken.Where(r => r.Slot == s.Slot).Sum(r => r.PartySize),
                venue.MaxCapacityPerSlot))
        ];
    }

    /// <summary>La tarjeta de ocupación de un restaurante en una fecha.</summary>
    public static VenueOccupancy Occupancy(Venue venue, DateOnly date, IReadOnlyList<TableBooking> day)
    {
        var mine = day.Where(r => r.VenueId == venue.Id).ToList();
        var slots = Slots(venue, date, mine);
        var active = mine.Where(r => r.IsActive).ToList();

        return new VenueOccupancy(
            venue.Id,
            venue.Name,
            active.Sum(r => r.PartySize),
            active.Count,

            // El turno más cargado manda el color de la tira.
            slots.OrderByDescending(s => s.Percent).ThenBy(s => s.Slot).FirstOrDefault(),
            venue.CuisineType,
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
