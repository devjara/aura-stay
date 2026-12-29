using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Cleaning.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// La vista Reservas del panel y el detalle de una unidad: lee unidades,
/// estancias, bloqueos, portales, pulseras, lectores y pedidos que ya existen.
/// </summary>
public sealed class ReceptionBoardService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    TimeProvider clock)
{
    public const int DoorDays = 7;

    private static readonly BookingStatus[] Occupying =
        [BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn, BookingStatus.CheckedOut];

    private static readonly DeviceKind[] Readers = [DeviceKind.NfcReader, DeviceKind.QrScanner];

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>La vista Reservas de un día; <c>null</c> sin propiedad en la sesión.</summary>
    public async Task<DashboardReception?> GetAsync(DateOnly? day = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;

        var today = day ?? Today;
        await using var db = await factory.CreateDbContextAsync(ct);
        var board = await BoardAsync(db, propertyId, today, today.AddDays(DoorDays), ct);

        var cleanings = await CleaningRecords.InUseAsync(db, propertyId, ct) ? await CleaningRecords.LatestAsync(db, propertyId, ct) : null;

        var units = board.Units.Select(u =>
        {
            var days = Enumerable.Range(0, DoorDays).Select(i => board.Day(u, today.AddDays(i), today)).ToList();
            return new DoorUnit(u.Id, u.Name, u.Category, u.Style, days, u.CategoryOrder,
                cleanings is null ? CleaningState.None : CleaningRules.State(days[0].State, cleanings.GetValueOrDefault(u.Id)));
        }).ToList();

        var access = await AccessAsync(db, propertyId, today, units, ct);
        var doors = new DashboardDoorMap(today, units, access.UsesWristbands);
        var kpis = await KpisAsync(db, propertyId, today, units, access.UsesWristbands, ct);
        return new DashboardReception(doors, access, kpis);
    }

    /// <summary>
    /// Una unidad hoy, con su estancia, su gente y sus pedidos; <c>null</c> si
    /// no existe en la propiedad de la sesión.
    /// </summary>
    public async Task<DashboardUnitToday?> GetUnitAsync(Guid unitId, DateOnly? day = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId) return null;

        var today = day ?? Today;
        await using var db = await factory.CreateDbContextAsync(ct);
        var board = await BoardAsync(db, propertyId, today, today.AddDays(1), ct);
        var unit = board.Units.FirstOrDefault(u => u.Id == unitId);
        if (unit is null) return null;

        var door = board.Day(unit, today, today);
        var others = board.Units
            .Select(u => (u, board.Day(u, today, today)))
            .Where(x => x.Item2.Stay is not null)
            .Select(x => new UnitLink(x.u.Id, x.u.Name, x.Item2.State))
            .ToList();

        UnitStay? stay = null;
        if (door.Stay is { } s)
        {
            var people = await PeopleAsync(db, s, ct);
            var orders = await OrdersAsync(db, propertyId, s.BookingId, ct);
            stay = new UnitStay(s, people, orders);
        }

        var usesWristbands = await db.LuggageTags.AsNoTracking().AnyAsync(t => t.PropertyId == propertyId && t.Kind == TagKind.Wristband, ct);
        return new DashboardUnitToday(unit.Id, unit.Name, unit.Category, unit.Style, today, door.State, stay, others, usesWristbands,
            CabinArt.For(unit.Id, board.Units.Select(u => u.Id)));
    }

    private sealed record UnitRow(Guid Id, string Name, string Category, DoorStyle Style, bool Maintenance, int CategoryOrder);

    private sealed record Board(
        IReadOnlyList<UnitRow> Units,
        ILookup<Guid, (DateOnly Start, DateOnly End)> Blocks,
        ILookup<Guid, DoorStay> Stays)
    {
        public DoorDay Day(UnitRow unit, DateOnly day, DateOnly today) => DoorRules.Resolve(
            day, today, unit.Maintenance,
            Blocks[unit.Id].Any(b => b.Start <= day && b.End > day),
            Stays[unit.Id]);
    }

    private static async Task<Board> BoardAsync(AppDbContext db, Guid propertyId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var units = await db.Units.AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status != UnitStatus.Inactive)
            .Select(u => new
            {
                u.Id,
                u.Name,
                u.UnitCategoryId,
                Category = u.Category != null ? u.Category.Name : "",
                Sort = u.Category != null ? u.Category.SortOrder : 0,
                Chosen = u.Category != null ? u.Category.DoorStyle : null,
                u.BasePrice,
                u.Status
            })
            .ToListAsync(ct);

        var styles = DoorRules.Styles(units
            .GroupBy(u => u.UnitCategoryId)
            .Select(g => new DoorRules.CategoryPrice(g.Key, g.Average(u => u.BasePrice), g.First().Sort, g.First().Chosen)));

        var rows = units
            .Select(u => new UnitRow(u.Id, u.Name, u.Category, styles[u.UnitCategoryId], u.Status == UnitStatus.Maintenance, u.Sort))
            .OrderBy(u => u.Style).ThenBy(u => u.CategoryOrder).ThenBy(u => u.Category).ThenBy(u => u.Name.Length).ThenBy(u => u.Name)
            .ToList();

        var blocks = await db.ManualBlocks.AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.ReleasedAtUtc == null && b.StartDate < to && b.EndDate > from)
            .Select(b => new { b.UnitId, b.StartDate, b.EndDate })
            .ToListAsync(ct);

        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.PropertyId == propertyId && Occupying.Contains(b.Status) && b.CheckIn <= to && b.CheckOut >= from)
            .Select(b => new
            {
                b.Id,
                b.UnitId,
                b.BookingCode,
                First = b.Guest != null ? b.Guest.FirstName : null,
                Last = b.Guest != null ? b.Guest.LastName : null,
                b.Status,
                b.Adults,
                b.Children,
                b.CheckIn,
                b.CheckOut,
                b.TotalAmount,
                b.PaidAmount
            })
            .ToListAsync(ct);

        var ids = bookings.Select(b => b.Id).ToList();
        var portals = (await db.GuestPortalAccess.AsNoTracking()
                .Where(a => a.PropertyId == propertyId && ids.Contains(a.BookingId))
                .Select(a => a.BookingId)
                .ToListAsync(ct))
            .ToHashSet();

        var worn = (await db.WristbandAssignments.AsNoTracking()
                .Where(a => a.PropertyId == propertyId && a.ReturnedAtUtc == null && ids.Contains(a.BookingId))
                .GroupBy(a => a.BookingId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync(ct))
            .ToDictionary(x => x.Key, x => x.Count);

        var stays = bookings.ToLookup(b => b.UnitId, b => new DoorStay(
            b.Id,
            b.BookingCode,
            GuestName(b.First, b.Last, b.BookingCode),
            b.Status,
            b.Adults,
            b.Children,
            b.CheckIn,
            b.CheckOut,
            Math.Max(0m, b.TotalAmount - b.PaidAmount),
            portals.Contains(b.Id),
            worn.GetValueOrDefault(b.Id)));

        return new Board(rows, blocks.ToLookup(b => b.UnitId, b => (b.StartDate, b.EndDate)), stays);
    }

    private static string GuestName(string? first, string? last, string code)
    {
        var name = $"{first} {last}".Trim();
        return name.Length > 0 ? name : $"Reserva {code}";
    }

    private static async Task<DashboardAccess> AccessAsync(AppDbContext db, Guid propertyId, DateOnly today, IReadOnlyList<DoorUnit> units, CancellationToken ct)
    {
        var todays = units.Select(u => u.Days[0]).Where(d => d.Stay is not null).Select(d => d.Stay!).ToList();
        var inHouse = todays.Where(s => s.InHouse).ToList();
        var arrivals = todays.Where(s => s.CheckIn == today && !s.InHouse).ToList();

        var stock = await db.LuggageTags.AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.Kind == TagKind.Wristband)
            .Select(t => new { t.Id, t.Code, t.Condition })
            .ToListAsync(ct);
        var taken = await db.WristbandAssignments.AsNoTracking()
            .Where(a => a.PropertyId == propertyId && a.ReturnedAtUtc == null)
            .Select(a => a.LuggageTagId)
            .ToListAsync(ct);
        var inLuggage = await db.LuggageTickets.AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.DeliveredAtUtc == null && t.WristbandId != null)
            .Select(t => t.WristbandId!)
            .ToListAsync(ct);
        var wristbands = stock.Count(t => t.Condition == TagCondition.Ok && !taken.Contains(t.Id)
            && !inLuggage.Contains(t.Code, StringComparer.OrdinalIgnoreCase));

        var readers = await db.Peripherals.AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.IsActive && Readers.Contains(p.Kind))
            .OrderBy(p => p.Station).ThenBy(p => p.Name)
            .Select(p => new DashboardReader(p.Name, p.Kind, p.Station, p.LastProbeOk))
            .ToListAsync(ct);

        return new DashboardAccess(
            inHouse.Count,
            inHouse.Count(s => s.PortalActive),
            arrivals.Count,
            arrivals.Count(s => !s.PortalActive),
            wristbands,
            readers,
            taken.Count,
            stock.Count);
    }

    private async Task<IReadOnlyList<DashboardKpi>> KpisAsync(
        AppDbContext db, Guid propertyId, DateOnly today, IReadOnlyList<DoorUnit> units, bool usesWristbands, CancellationToken ct)
    {
        var sellable = units.Count(u => u.Days[0].State is not (DoorState.Maintenance or DoorState.Blocked));
        var tonight = units.Count(u => DoorRules.SleepsTonight(u.Days[0].State));

        var month = new DateOnly(today.Year, today.Month, 1);
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(month.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);
        var toUtc = TimeZoneInfo.ConvertTimeToUtc(month.AddMonths(1).ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

        var sources = await db.Bookings.AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status != BookingStatus.Cancelled && b.CreatedAtUtc >= fromUtc && b.CreatedAtUtc < toUtc)
            .Select(b => b.Source)
            .ToListAsync(ct);
        var direct = sources.Count(s => s is BookingSource.WebDirect or BookingSource.Manual);

        var extras = await db.ServiceOrders.AsNoTracking()
            .Where(o => o.PropertyId == propertyId && o.State == ServiceOrderState.Delivered && o.DeliveredAtUtc >= fromUtc && o.DeliveredAtUtc < toUtc)
            .SumAsync(o => (decimal?)o.Total, ct) ?? 0m;

        var kpis = new List<DashboardKpi>
        {
            Kpi("occupancy", "Ocupación esta noche", sellable == 0 ? 0 : Math.Round(tonight * 100m / sellable, 1)),
            Kpi("direct", "Venta directa del mes", sources.Count == 0 ? 0 : Math.Round(direct * 100m / sources.Count, 1)),
            Kpi("bookings", "Reservas directas del mes", direct),
            Kpi("upsell", "Extras vendidos en el mes", extras)
        };

        var arrived = units.Select(u => u.Days[0].Stay).OfType<DoorStay>().Where(s => s.CheckIn == today && s.InHouse).ToList();
        if (usesWristbands && arrived.Count > 0)
            kpis.Add(Kpi("wristbands_on_arrival", "Pulseras puestas al llegar",
                Math.Round(arrived.Count(s => s.WristbandsComplete) * 100m / arrived.Count, 1)));

        return kpis;
    }

    private static DashboardKpi Kpi(string key, string title, decimal actual)
    {
        var metric = StaffGoalCatalog.Find(key)!;
        return new DashboardKpi(key, title, metric.Unit, metric.Rule, actual, metric.Target);
    }

    private static async Task<IReadOnlyList<StayPerson>> PeopleAsync(AppDbContext db, DoorStay stay, CancellationToken ct)
    {
        var companions = await db.BookingGuests.AsNoTracking()
            .Where(g => g.BookingId == stay.BookingId)
            .OrderBy(g => g.SortOrder)
            .Select(g => new StayPerson(g.Name, g.IsChild ? StayPersonRole.Child : StayPersonRole.Companion))
            .ToListAsync(ct);

        var people = new List<StayPerson> { new(stay.Guest, StayPersonRole.Holder) };
        people.AddRange(companions);
        while (people.Count < stay.People) people.Add(new StayPerson("Sin nombre", StayPersonRole.Unnamed));
        return people;
    }

    private static async Task<IReadOnlyList<StayOrder>> OrdersAsync(AppDbContext db, Guid propertyId, Guid bookingId, CancellationToken ct) =>
        await db.ServiceOrders.AsNoTracking()
            .Where(o => o.PropertyId == propertyId && o.BookingId == bookingId && o.State != ServiceOrderState.Cancelled)
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => new StayOrder(
                o.Id,
                o.Code,
                o.CreatedAtUtc,
                o.Channel,
                o.State,
                o.Total,
                o.ChargeReference != null,
                o.Lines.OrderBy(l => l.Name).Select(l => new StayOrderLine(l.Name, l.Quantity, l.LineTotal, l.Category)).ToList()))
            .ToListAsync(ct);
}
