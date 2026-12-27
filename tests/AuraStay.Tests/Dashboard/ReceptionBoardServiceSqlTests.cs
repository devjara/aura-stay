using AuraStay.Web.Features.Dashboard;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// La vista Reservas contra SQL Server. Trabaja en un día lejano, sin reservas
/// de los datos de prueba, y borra lo que creó.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ReceptionBoardServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(310);

    private readonly List<Guid> _bookings = [];
    private readonly List<Guid> _blocks = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.ServiceOrderLines.Where(l => db.ServiceOrders.Any(o => o.Id == l.ServiceOrderId && _bookings.Contains(o.BookingId))).ExecuteDeleteAsync();
        await db.ServiceOrders.Where(o => _bookings.Contains(o.BookingId)).ExecuteDeleteAsync();
        await db.GuestPortalAccess.Where(p => _bookings.Contains(p.BookingId)).ExecuteDeleteAsync();
        await db.BookingGuests.Where(g => _bookings.Contains(g.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
        await db.ManualBlocks.Where(b => _blocks.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Cada puerta dice lo que pasa ese día: llega, ya llegó, sale, sale y
    /// llega, o está bloqueada. La ocupación cuenta solo a quien duerme ahí.
    /// </summary>
    [Fact]
    public async Task Each_door_tells_what_happens_on_the_day()
    {
        var units = await UnitsAsync();
        await BookAsync(units[0], Day, Day.AddDays(2), BookingStatus.Confirmed);
        await BookAsync(units[1], Day, Day.AddDays(1), BookingStatus.CheckedIn);
        await BookAsync(units[2], Day.AddDays(-2), Day, BookingStatus.CheckedIn);
        await BookAsync(units[3], Day.AddDays(-1), Day, BookingStatus.CheckedIn);
        await BookAsync(units[3], Day, Day.AddDays(3), BookingStatus.Confirmed);
        await BlockAsync(units[4], Day, Day.AddDays(1));

        var board = (await Service().GetAsync(Day))!;
        var states = board.Doors.Units.ToDictionary(u => u.Id, u => u.Days[0].State);

        Assert.Equal(ReceptionBoardService.DoorDays, board.Doors.Days);
        Assert.Equal(DoorState.Arriving, states[units[0]]);
        Assert.Equal(DoorState.Occupied, states[units[1]]);
        Assert.Equal(DoorState.Departing, states[units[2]]);
        Assert.Equal(DoorState.Turnover, states[units[3]]);
        Assert.Equal(DoorState.Blocked, states[units[4]]);
        Assert.Equal(DoorState.Occupied, board.Doors.Units.Single(u => u.Id == units[0]).Days[1].State);

        var sellable = states.Values.Count(s => s is not (DoorState.Maintenance or DoorState.Blocked));
        var occupancy = board.Kpis.Single(k => k.Key == "occupancy");
        Assert.Equal(Math.Round(3 * 100m / sellable, 1), occupancy.Actual);
        Assert.Equal(["occupancy", "direct", "bookings", "upsell"], board.Kpis.Select(k => k.Key).Take(4));
    }

    /// <summary>
    /// Accesos cuenta portales de quienes ya están en casa y avisa de las
    /// llegadas que aún no tienen el suyo.
    /// </summary>
    [Fact]
    public async Task Access_counts_portals_and_arrivals_without_one()
    {
        var units = await UnitsAsync();
        var inHouse = await BookAsync(units[0], Day.AddDays(-1), Day.AddDays(1), BookingStatus.CheckedIn);
        await BookAsync(units[1], Day.AddDays(-1), Day.AddDays(2), BookingStatus.CheckedIn);
        var ready = await BookAsync(units[2], Day, Day.AddDays(2), BookingStatus.Confirmed);
        await BookAsync(units[3], Day, Day.AddDays(2), BookingStatus.Confirmed);
        await PortalAsync(inHouse);
        await PortalAsync(ready);

        var access = (await Service().GetAsync(Day))!.Access;

        Assert.Equal((2, 1), (access.InHouse, access.PortalsActive));
        Assert.Equal((2, 1), (access.ArrivalsToday, access.ArrivalsWithoutPortal));
    }

    /// <summary>
    /// El detalle junta al titular, a sus acompañantes y a los que faltan por
    /// nombrar, y lista los pedidos del más nuevo al más viejo sin los cancelados.
    /// </summary>
    [Fact]
    public async Task The_unit_detail_joins_people_and_room_orders()
    {
        var units = await UnitsAsync();
        var booking = await BookAsync(units[0], Day.AddDays(-1), Day.AddDays(2), BookingStatus.CheckedIn, adults: 3, children: 1);
        await CompanionAsync(booking, "Carla Ríos", child: false, order: 1);
        await CompanionAsync(booking, "Sara Ríos", child: true, order: 2);
        var older = await OrderAsync(booking, ServiceOrderState.Delivered, DateTime.UtcNow.AddHours(-3));
        var newer = await OrderAsync(booking, ServiceOrderState.Received, DateTime.UtcNow.AddHours(-1));
        await OrderAsync(booking, ServiceOrderState.Cancelled, DateTime.UtcNow);

        var unit = (await Service().GetUnitAsync(units[0], Day))!;
        var stay = unit.Stay!;

        Assert.Equal(DoorState.Occupied, unit.State);
        Assert.Equal(
            [StayPersonRole.Holder, StayPersonRole.Companion, StayPersonRole.Child, StayPersonRole.Unnamed],
            stay.People.Select(p => p.Role));
        Assert.Equal(1, stay.MissingNames);
        Assert.Equal([newer, older], stay.Orders.Select(o => o.Id));
        Assert.Equal(2, stay.Orders[1].Lines.Single().Quantity);
        Assert.Contains(unit.Others, o => o.Id == units[0]);
    }

    /// <summary>El detalle enseña la misma cabaña que el directorio, también en las unidades sin estancia.</summary>
    [Fact]
    public async Task The_detail_shows_the_same_cabin_as_the_directory()
    {
        var board = (await Service().GetAsync(Day))!;
        var directory = CabinArt.Assign(board.Doors.Units.Select(u => u.Id));

        Assert.NotEmpty(directory);
        foreach (var (id, image) in directory)
            Assert.Equal(image, (await Service().GetUnitAsync(id, Day))!.CabinImage);
    }

    /// <summary>Una unidad de otra propiedad, o una sesión sin propiedad, no abre nada.</summary>
    [Fact]
    public async Task Another_property_unit_or_no_property_opens_nothing()
    {
        var units = await UnitsAsync();
        Assert.Null(await Service(Guid.NewGuid()).GetUnitAsync(units[0], Day));
        Assert.Null(await Service(null).GetAsync(Day));
        Assert.Null(await Service().GetUnitAsync(Guid.NewGuid(), Day));
    }

    private ReceptionBoardService Service() => Service(SeedIds.Property);

    private ReceptionBoardService Service(Guid? propertyId) =>
        new(new Factory(database), new Tenant(propertyId), TimeProvider.System);

    private async Task<List<Guid>> UnitsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Units
            .Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Id)
            .ToListAsync();
    }

    private async Task<Guid> BookAsync(Guid unitId, DateOnly checkIn, DateOnly checkOut, BookingStatus status, int adults = 2, int children = 0)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            BookingCode = $"RCP-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = adults,
            Children = children,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 2000m,
            TotalAmount = 2000m,
            PaidAmount = 0m,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
    }

    private async Task BlockAsync(Guid unitId, DateOnly start, DateOnly end)
    {
        await using var db = database.CreateContext();
        var block = new E.ManualBlock
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            StartDate = start,
            EndDate = end,
            Reason = BlockKind.Maintenance,
            CreatedByUserId = SeedIds.Management,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.ManualBlocks.Add(block);
        await db.SaveChangesAsync();
        _blocks.Add(block.Id);
    }

    private async Task PortalAsync(Guid bookingId)
    {
        await using var db = database.CreateContext();
        db.GuestPortalAccess.Add(new E.GuestPortalAccess
        {
            BookingId = bookingId,
            PropertyId = SeedIds.Property,
            PinHash = "prueba",
            IssuedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private async Task CompanionAsync(Guid bookingId, string name, bool child, int order)
    {
        await using var db = database.CreateContext();
        db.BookingGuests.Add(new E.BookingGuest { Id = Guid.CreateVersion7(), BookingId = bookingId, Name = name, IsChild = child, SortOrder = order });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> OrderAsync(Guid bookingId, ServiceOrderState state, DateTime createdAtUtc)
    {
        await using var db = database.CreateContext();
        var order = new E.ServiceOrder
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            BookingId = bookingId,
            Code = $"T{Guid.NewGuid():N}"[..20],
            CommandId = Guid.NewGuid(),
            Channel = ServiceOrderChannel.Portal,
            Billing = ServiceOrderBilling.Room,
            State = state,
            Total = 170m,
            CreatedAtUtc = createdAtUtc,
            DeliveredAtUtc = state == ServiceOrderState.Delivered ? createdAtUtc.AddMinutes(30) : null,
            CancelReason = state == ServiceOrderState.Cancelled ? "Prueba" : null,
            CancelledAtUtc = state == ServiceOrderState.Cancelled ? createdAtUtc : null,
            Lines =
            [
                new E.ServiceOrderLine
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = SeedIds.Property,
                    CatalogKey = "beer",
                    Name = "Cerveza artesanal",
                    Category = "Alimentos",
                    CategoryTone = CategoryTone.Peach,
                    Area = "Bar",
                    UnitPrice = 85m,
                    Quantity = 2,
                    LineTotal = 170m
                }
            ]
        };

        db.ServiceOrders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    private sealed class Tenant(Guid? propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }
}
