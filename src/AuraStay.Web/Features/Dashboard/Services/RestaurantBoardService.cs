using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// La vista Restaurante del panel y el detalle de una mesa: lee restaurantes,
/// reservas de mesa y, si la mesa es de un huésped, su estancia.
/// </summary>
public sealed class RestaurantBoardService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    TimeProvider clock)
{
    public const int WeekDays = 7;

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>La vista Restaurante de un día; <c>null</c> sin propiedad en la sesión.</summary>
    public async Task<DashboardRestaurantView?> GetAsync(DateOnly? day = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;

        var today = day ?? Today;
        await using var db = await factory.CreateDbContextAsync(ct);

        var places = await db.Restaurants.AsNoTracking()
            .Where(r => r.PropertyId == propertyId && r.IsActive && !r.IsDeleted)
            .OrderBy(r => r.Name)
            .Select(r => new { r.Id, r.Name, r.MaxCapacityPerSlot })
            .ToListAsync(ct);
        var ids = places.Select(p => p.Id).ToList();

        var tables = await TablesAsync(db, ids, today, today, ct);

        var restaurants = places.Select(p => new FloorRestaurant(p.Id, p.Name, p.MaxCapacityPerSlot,
                tables.Where(t => t.RestaurantId == p.Id).Select(t => t.Time).Distinct().Order().ToList()))
            .ToList();

        var last = today.AddDays(WeekDays - 1);
        var ahead = await db.RestaurantReservations.AsNoTracking()
            .Where(r => ids.Contains(r.RestaurantId) && r.ReservationDate >= today && r.ReservationDate <= last)
            .Where(r => r.Status != TableStatus.Cancelled && r.Status != TableStatus.NoShow && r.Status != TableStatus.Waiting && r.JoinedIntoId == null)
            .GroupBy(r => r.ReservationDate)
            .Select(g => new { Day = g.Key, Covers = g.Sum(r => r.PartySize), Tables = g.Count() })
            .ToListAsync(ct);

        var week = Enumerable.Range(0, WeekDays)
            .Select(i => today.AddDays(i))
            .Select(d => ahead.FirstOrDefault(a => a.Day == d) is { } a ? new FloorDay(d, a.Covers, a.Tables) : new FloorDay(d, 0, 0))
            .ToList();

        var floor = new RestaurantFloor(today, restaurants, tables, week);
        return new DashboardRestaurantView(floor, FloorRules.Kpis(floor));
    }

    /// <summary>
    /// Una mesa con quién viene y las demás de su turno; <c>null</c> si no es
    /// de un restaurante de la propiedad de la sesión.
    /// </summary>
    public async Task<DashboardTableToday?> GetTableAsync(Guid tableId, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;

        await using var db = await factory.CreateDbContextAsync(ct);
        var head = await (
                from r in db.RestaurantReservations.AsNoTracking()
                join place in db.Restaurants.AsNoTracking() on r.RestaurantId equals place.Id
                where r.Id == tableId && place.PropertyId == propertyId && !place.IsDeleted && r.JoinedIntoId == null
                select new { r.RestaurantId, r.ReservationDate, r.TimeSlot, place.Name })
            .FirstOrDefaultAsync(ct);
        if (head is null) return null;

        var day = await TablesAsync(db, [head.RestaurantId], head.ReservationDate, head.ReservationDate, ct, includeCancelled: true);
        var table = day.Single(t => t.Id == tableId);
        var sameTurn = day.Where(t => t.Time == head.TimeSlot && t.Status != TableStatus.Cancelled).ToList();

        string? code = null;
        var people = new List<StayPerson> { new(table.Guest, StayPersonRole.Holder) };
        if (table.BookingId is { } bookingId)
        {
            code = await db.Bookings.AsNoTracking().Where(b => b.Id == bookingId).Select(b => b.BookingCode).FirstOrDefaultAsync(ct);
            var companions = await db.BookingGuests.AsNoTracking()
                .Where(g => g.BookingId == bookingId)
                .OrderBy(g => g.SortOrder)
                .Select(g => new StayPerson(g.Name, g.IsChild ? StayPersonRole.Child : StayPersonRole.Companion))
                .ToListAsync(ct);
            people.AddRange(companions.Where(c => !string.Equals(c.Name, table.Guest, StringComparison.OrdinalIgnoreCase)));
        }

        people = people.Take(Math.Max(1, table.Party)).ToList();
        while (people.Count < table.Party) people.Add(new StayPerson($"Comensal {people.Count + 1}", StayPersonRole.Unnamed));

        return new DashboardTableToday(table, head.Name, code, people, sameTurn);
    }

    private static async Task<List<FloorTable>> TablesAsync(
        AppDbContext db, IReadOnlyCollection<Guid> restaurants, DateOnly first, DateOnly last, CancellationToken ct, bool includeCancelled = false) =>
        await (
                from r in db.RestaurantReservations.AsNoTracking()
                join b in db.Bookings.AsNoTracking() on r.BookingId equals (Guid?)b.Id into stays
                from b in stays.DefaultIfEmpty()
                where restaurants.Contains(r.RestaurantId) && r.ReservationDate >= first && r.ReservationDate <= last
                where r.Status != TableStatus.Waiting && r.JoinedIntoId == null && (includeCancelled || r.Status != TableStatus.Cancelled)
                orderby r.TimeSlot, r.GuestName
                select new FloorTable(
                    r.Id,
                    r.RestaurantId,
                    r.TimeSlot,
                    r.GuestName,
                    r.PartySize,
                    r.Status,
                    r.BookingId,
                    b != null && b.Unit != null ? b.Unit.Name : null,
                    r.DietaryNotes))
            .ToListAsync(ct);
}
