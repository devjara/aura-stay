using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Live;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// La comanda, las cuentas y el reparto de propinas contra SQL Server, por
/// los stores. Cada prueba crea su restaurante, su carta y, si cobra, la caja
/// abierta, y lo borra todo al terminar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class TableServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly Guid Property = SeedIds.Property;
    private static readonly CashStaffCard Manager = new(SeedIds.Management.ToString(), "Gerencia");

    private readonly List<Guid> _restaurants = [];
    private readonly List<Guid> _bookings = [];
    private Guid? _shift;
    private Guid? _managerShift;
    private Guid _restaurant;

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        var restaurant = new E.Restaurant
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            Name = $"Terraza {Guid.NewGuid():N}"[..20],
            CuisineType = "Mexicana",
            MaxCapacityPerSlot = 40
        };

        db.Restaurants.Add(restaurant);
        db.RestaurantSchedules.AddRange(Enum.GetValues<DayOfWeek>().Select(day => new E.RestaurantSchedule { Id = Guid.CreateVersion7(), RestaurantId = restaurant.Id, DayOfWeek = (byte)day, CategoryId = MealTags.Dinner.Id, OpenTime = new(19, 0), CloseTime = new(23, 0) }));
        await db.SaveChangesAsync();
        _restaurants.Add(restaurant.Id);
        _restaurant = restaurant.Id;
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        var tables = db.RestaurantReservations.IgnoreQueryFilters().Where(r => _restaurants.Contains(r.RestaurantId)).Select(r => r.Id);
        var checks = db.TableChecks.IgnoreQueryFilters().Where(c => tables.Contains(c.RestaurantReservationId)).Select(c => c.Id);

        await db.TableOrderLines.IgnoreQueryFilters().Where(l => tables.Contains(l.RestaurantReservationId)).ExecuteDeleteAsync();
        await db.TableChecks.IgnoreQueryFilters().Where(c => checks.Contains(c.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.PaymentId, (Guid?)null).SetProperty(c => c.TipPaymentId, (Guid?)null));
        await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId != null && checks.Contains(p.TableCheckId.Value)).ExecuteDeleteAsync();
        await db.TableChecks.IgnoreQueryFilters().Where(c => checks.Contains(c.Id)).ExecuteDeleteAsync();
        await db.ReservationDietFlags.Where(f => tables.Contains(f.RestaurantReservationId)).ExecuteDeleteAsync();
        await db.RestaurantReservations.IgnoreQueryFilters().Where(r => _restaurants.Contains(r.RestaurantId)).ExecuteDeleteAsync();
        await db.DishDietTags.Where(t => db.Dishes.IgnoreQueryFilters().Any(d => d.Id == t.DishId && _restaurants.Contains(d.RestaurantId))).ExecuteDeleteAsync();
        await db.Dishes.IgnoreQueryFilters().Where(d => _restaurants.Contains(d.RestaurantId)).ExecuteDeleteAsync();
        await db.Restaurants.IgnoreQueryFilters().Where(r => _restaurants.Contains(r.Id)).ExecuteDeleteAsync();
        await db.Bookings.IgnoreQueryFilters().Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();

        foreach (var shift in new[] { _shift, _managerShift }.OfType<Guid>())
        {
            var ids = await db.CashOutflows.IgnoreQueryFilters().Where(o => o.CashShiftId == shift).Select(o => o.Id).ToListAsync();
            await db.TipPayouts.IgnoreQueryFilters().Where(p => ids.Contains(p.CashOutflowId)).ExecuteDeleteAsync();
            await db.CashOutflows.IgnoreQueryFilters().Where(o => o.CashShiftId == shift).ExecuteDeleteAsync();
            await db.CashShifts.IgnoreQueryFilters().Where(s => s.Id == shift).ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Quien llega sin reserva se sienta, pide y el aviso de alergia sale en
    /// su silla: «servir todo» deja ese platillo en cocina y servirlo uno por
    /// uno pide confirmar.
    /// </summary>
    [Fact]
    public async Task A_walk_in_orders_and_the_clashing_dish_waits_for_confirmation()
    {
        var shrimp = await DishAsync("Aguachile", 290m, DietTag.Shellfish, DietTag.GlutenFree);
        var salad = await DishAsync("Ensalada", 180m, DietTag.GlutenFree, DietTag.Vegan);

        var unnamed = await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.WalkInAsync(Property, _restaurant, new(3, "  ")));
        Assert.Equal(TableHistoryStore.NameMessage, unnamed.Message);
        var table = await Orders.WalkInAsync(Property, _restaurant, new(3, "Familia Soto"));
        Assert.Equal(TableStatus.Seated, table.Status);

        await Orders.SetFlagsAsync(Property, table.ReservationId, 2, [DietFlag.Shellfish]);
        await Orders.AddLineAsync(Property, table.ReservationId, 1, shrimp, 1, null, SeedIds.Reception);
        await Orders.AddLineAsync(Property, table.ReservationId, 2, shrimp, 1, "sin cebolla", SeedIds.Reception);
        var view = await Orders.AddLineAsync(Property, table.ReservationId, 2, salad, 2, null, SeedIds.Reception);

        var clash = Assert.Single(view.Lines, l => l.HasClash);
        Assert.Equal(2, clash.Seat);
        Assert.Equal([DietFlag.Shellfish], clash.Clashes);
        Assert.All(view.Lines, l => Assert.Equal(TableLineState.Pending, l.State));
        Assert.Equal(290m + 290m + 360m, view.Total);

        view = await Orders.SendToKitchenAsync(Property, table.ReservationId);
        Assert.All(view.Lines, l => Assert.NotNull(l.SentAtUtc));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.SendToKitchenAsync(Property, table.ReservationId));

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeProvider.System.LocalTimeZone));
        var summary = Assert.Single(await Orders.TablesAsync(Property, _restaurant, today));
        Assert.Equal((0, 4, 0, 1), (summary.Pending, summary.InKitchen, summary.Served, summary.Clashes));
        Assert.NotNull(summary.OldestSentUtc);

        view = await Orders.ServeKitchenAsync(Property, table.ReservationId);
        Assert.Equal(TableLineState.InKitchen, view.Lines.Single(l => l.Id == clash.Id).State);
        Assert.Equal(2, view.Lines.Count(l => l.State == TableLineState.Served));

        summary = Assert.Single(await Orders.TablesAsync(Property, _restaurant, today));
        Assert.Equal((0, 1, 3, 1), (summary.Pending, summary.InKitchen, summary.Served, summary.Clashes));
        Assert.False(summary.AllServed);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.ServeAsync(Property, clash.Id, confirmClash: false));
        Assert.Contains("Mariscos", refused.Message);

        view = await Orders.ServeAsync(Property, clash.Id, confirmClash: true);
        Assert.All(view.Lines, l => Assert.Equal(TableLineState.Served, l.State));
    }

    /// <summary>
    /// La comanda llega a cocina con sus alergias; al marcar listo se avisa a cada mesero por lo suyo y no a quien lo marcó, y «servir» se lleva solo lo listo.
    /// </summary>
    [Fact]
    public async Task The_kitchen_hears_the_order_and_the_waiter_hears_when_it_is_ready()
    {
        var steak = await DishAsync("Rib eye", 420m, DietTag.GlutenFree);
        var soup = await DishAsync("Sopa", 120m, DietTag.GlutenFree);
        var (desk, alerts, live) = Desk(SeedIds.Management);
        var heard = new TaskCompletionSource();
        var own = false;
        using var other = live.Subscribe(Property, LiveFeed.Tables, new object(), () => { heard.TrySetResult(); return Task.CompletedTask; });
        using var mine = desk.Listen(() => { own = true; return Task.CompletedTask; });

        var table = (await Orders.WalkInAsync(Property, _restaurant, new(3, "Familia Soto"))).ReservationId;
        await Orders.SetFlagsAsync(Property, table, 2, [DietFlag.Shellfish]);
        await Orders.AddLineAsync(Property, table, 1, steak, 2, "término medio", SeedIds.Reception);
        await Orders.AddLineAsync(Property, table, 2, soup, 1, null, SeedIds.Management);
        await desk.SendToKitchenAsync(table);
        await heard.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var order = Assert.Single(alerts.Raised);
        Assert.Equal((TableAlerts.OrderSent, "Comanda nueva · Familia Soto", true), (order.EventKey, order.Title, order.Repeats));
        Assert.StartsWith("Alergias: silla 2, Mariscos. 2 × Rib eye (silla 1, término medio), 1 × Sopa (silla 2).", order.Message);
        Assert.DoesNotContain("Mariscos", System.Text.Json.JsonSerializer.Serialize(order.Data));

        await Orders.AddLineAsync(Property, table, 3, soup, 1, null, SeedIds.Reception);
        await desk.SendToKitchenAsync(table);
        Assert.StartsWith("1 × Sopa (silla 3).", alerts.Raised[^1].Message);

        alerts.Raised.Clear();
        var view = await desk.GetAsync(table);
        view = await desk.ReadyAsync(table, view!.Lines.Single(l => l.Name == "Rib eye").Id);
        var ready = Assert.Single(alerts.Raised);
        Assert.Equal((TableAlerts.OrderReady, (Guid?)SeedIds.Reception), (ready.EventKey, ready.TargetUserId));

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeProvider.System.LocalTimeZone));
        var summary = Assert.Single(await Orders.TablesAsync(Property, _restaurant, today));
        Assert.Equal((2, 2), (summary.InKitchen, summary.Ready));

        view = await desk.ServeKitchenAsync(table);
        Assert.Equal("Rib eye", Assert.Single(view.Lines, l => l.State == TableLineState.Served).Name);

        alerts.Raised.Clear();
        await desk.ReadyAsync(table);
        Assert.Equal((Guid?)SeedIds.Reception, Assert.Single(alerts.Raised).TargetUserId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => desk.ReadyAsync(table));
        Assert.False(own);

        var (waiter, _, _) = Desk(SeedIds.Reception);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => waiter.ReadyAsync(table));
        Assert.Equal(TableServiceDesk.NoKitchenMessage, refused.Message);
    }

    /// <summary>
    /// Pedir lo mismo para la misma silla suma en su renglón, salvo que cambie la
    /// nota o la silla, o que ya se haya mandado. Quitar baja de uno en uno.
    /// </summary>
    [Fact]
    public async Task Repeating_a_dish_adds_to_its_line_until_it_is_sent()
    {
        var dish = await DishAsync("Tacos", 150m);
        var table = (await Orders.WalkInAsync(Property, _restaurant, new(2, "Familia Soto"))).ReservationId;

        await Orders.AddLineAsync(Property, table, 1, dish, 1, null, null);
        var view = await Orders.AddLineAsync(Property, table, 1, dish, 1, null, null);
        Assert.Equal(2, Assert.Single(view.Lines).Quantity);

        await Orders.AddLineAsync(Property, table, 1, dish, 1, "sin cebolla", null);
        view = await Orders.AddLineAsync(Property, table, 2, dish, 1, null, null);
        Assert.Equal(3, view.Lines.Count);
        Assert.Equal(600m, view.Total);

        var repeated = view.Lines.Single(l => l.Quantity == 2).Id;
        view = await Orders.RemoveLineAsync(Property, repeated);
        Assert.Equal(1, view.Lines.Single(l => l.Id == repeated).Quantity);

        await Orders.SendToKitchenAsync(Property, table);
        view = await Orders.AddLineAsync(Property, table, 1, dish, 1, null, null);
        Assert.Equal(1, view.Lines.Single(l => l.State == TableLineState.Pending).Quantity);
        Assert.Equal(4, view.Lines.Count);

        view = await Orders.AddLineAsync(Property, table, 1, dish, 20, null, null);
        Assert.Equal([1, 20], view.Lines.Where(l => l.State == TableLineState.Pending).Select(l => l.Quantity).Order());
    }

    /// <summary>
    /// Lo que no salió a cocina se quita; lo mandado ya no. Una silla que no
    /// existe y un platillo agotado tampoco entran.
    /// </summary>
    [Fact]
    public async Task Only_unsent_dishes_come_off_and_impossible_orders_are_refused()
    {
        var dish = await DishAsync("Tacos", 150m);
        var gone = await DishAsync("Pescado del día", 320m, available: false);
        var table = await Orders.WalkInAsync(Property, _restaurant, new(2, "Familia Soto"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, table.ReservationId, 3, dish, 1, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, table.ReservationId, 1, gone, 1, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, table.ReservationId, 1, dish, 21, null, null));

        var view = await Orders.AddLineAsync(Property, table.ReservationId, 1, dish, 1, null, null);
        view = await Orders.RemoveLineAsync(Property, view.Lines[0].Id);
        Assert.Empty(view.Lines);

        view = await Orders.AddLineAsync(Property, table.ReservationId, 2, dish, 1, null, null);
        await Orders.SendToKitchenAsync(Property, table.ReservationId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.RemoveLineAsync(Property, view.Lines[0].Id));
    }

    /// <summary>
    /// Sin reserva también se respeta el cupo: cuentan los reservados del horario en curso y todos los sentados, que a la hora siguiente siguen ocupando.
    /// </summary>
    [Fact]
    public async Task A_walk_in_only_takes_the_seats_that_are_left()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 3, 4, 20, 10, 0, TimeSpan.Zero));
        var orders = new TableOrderStore(new Factory(database), clock, NullLogger<TableOrderStore>.Instance);
        await using (var db = database.CreateContext())
        {
            db.Add(Reserved(new(21, 0), 30));
            db.Add(Reserved(new(20, 0), 25));
            db.Add(Reserved(new(20, 0), 9, TableStatus.Cancelled));
            await db.SaveChangesAsync();
        }

        await orders.WalkInAsync(Property, _restaurant, new(5, "Prueba"));
        var room = await orders.RoomAsync(Property, _restaurant);
        Assert.Equal((new TimeOnly(20, 0), 5, 25, 10), (room.Seating, room.Seated, room.Expected, room.Free));

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => orders.WalkInAsync(Property, _restaurant, new(11, "Prueba")));
        Assert.Equal("Quedan 10 lugares y son 11.", refusal.Message);
        await orders.WalkInAsync(Property, _restaurant, new(10, "Prueba"));
        Assert.Equal(0, (await orders.RoomAsync(Property, _restaurant)).Free);

        clock.Advance(TimeSpan.FromHours(2));
        room = await orders.RoomAsync(Property, _restaurant);
        Assert.Equal((new TimeOnly(22, 0), 15, 0, 25), (room.Seating, room.Seated, room.Expected, room.Free));

        E.RestaurantReservation Reserved(TimeOnly time, int people, TableStatus status = TableStatus.Confirmed) => new()
        {
            Id = Guid.CreateVersion7(), RestaurantId = _restaurant, ReservationDate = new(2027, 3, 4), TimeSlot = time,
            PartySize = people, GuestName = "Prueba", Status = status, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        };
    }

    /// <summary>
    /// Fuera de horario no se sienta a nadie. Con lugar pero con gente esperando,
    /// quien llega pasa a la lista; de ahí se sienta o se va, sin contar como mesa mientras espera.
    /// </summary>
    [Fact]
    public async Task Arrivals_wait_their_turn_and_nobody_sits_outside_the_schedule()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 3, 4, 17, 0, 0, TimeSpan.Zero));
        var orders = new TableOrderStore(new Factory(database), clock, NullLogger<TableOrderStore>.Instance);
        var day = new DateOnly(2027, 3, 4);

        var closed = await Assert.ThrowsAsync<InvalidOperationException>(() => orders.WalkInAsync(Property, _restaurant, new(2, "Soto")));
        Assert.EndsWith("abre a las 19:00.", closed.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => orders.WaitAsync(Property, _restaurant, new(2, " ")));
        await orders.WaitAsync(Property, _restaurant, new(2, "Soto"));
        var soto = Assert.Single((await orders.RoomAsync(Property, _restaurant)).Queue);
        await Assert.ThrowsAsync<InvalidOperationException>(() => orders.SeatAsync(Property, soto.Id));

        clock.Advance(TimeSpan.FromHours(3));
        Assert.Empty(await orders.TablesAsync(Property, _restaurant, day));
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => orders.WalkInAsync(Property, _restaurant, new(2, "Prado")));
        Assert.Equal("Hay 1 grupo esperando antes.", refusal.Message);
        await orders.WaitAsync(Property, _restaurant, new(3, "Prado"));

        var seated = await orders.SeatAsync(Property, soto.Id);
        Assert.Equal((TableStatus.Seated, new TimeOnly(20, 0)), (seated.Status, seated.Time));
        var prado = Assert.Single((await orders.RoomAsync(Property, _restaurant)).Queue);
        await orders.LeaveAsync(Property, prado.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => orders.LeaveAsync(Property, soto.Id));

        Assert.Equal("Soto", Assert.Single(await orders.TablesAsync(Property, _restaurant, day)).GuestName);
        await orders.WalkInAsync(Property, _restaurant, new(2, "Prueba"));

        clock.Advance(TimeSpan.FromHours(3.5));
        await Assert.ThrowsAsync<InvalidOperationException>(() => orders.WaitAsync(Property, _restaurant, new(2, "Tarde")));
    }

    /// <summary>
    /// De cinco, uno paga con terminal y deja propina; los otros cuatro siguen
    /// en «Lo pendiente», y lo que pidan después cae en esa misma cuenta.
    /// </summary>
    [Fact]
    public async Task One_of_five_pays_and_the_rest_stays_pending()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Molcajete", 200m);
        var table = await ServedTableAsync(dish, seats: 5);

        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.Partial, PayNow: [1]));
        Assert.Equal(["Paga ahora", "Lo pendiente"], view.Checks.Select(c => c.Label));
        Assert.Equal([200m, 800m], view.Checks.Select(c => c.Subtotal));

        var now = view.Checks.Single(c => c.Label == "Paga ahora");
        view = await Checks.PayAsync(Property, now.Id, new CheckPayment(TableCheckBilling.Pos, 30m, TipByCard: true, "AUT-118"), SeedIds.Reception);

        var paid = view.Checks.Single(c => c.Id == now.Id);
        Assert.True(paid.IsClosed);
        Assert.Equal(30m, paid.TipCard);
        Assert.Equal(200m, view.Paid);
        Assert.Equal(800m, view.Due);

        await using (var db = database.CreateContext())
        {
            var payments = await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == now.Id).ToListAsync();
            Assert.Equal(2, payments.Count);
            Assert.All(payments, p => Assert.Equal(_shift, p.CashShiftId));
            Assert.All(payments, p => Assert.Null(p.BookingId));
            Assert.Equal(30m, payments.Single(p => p.PaymentType == PaymentType.Tip).Amount);
        }

        view = await Orders.AddLineAsync(Property, table, 4, dish, 1, null, null);
        var pending = view.Checks.Single(c => c.Label == "Lo pendiente");
        Assert.Equal(1000m, pending.Subtotal);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Checks.PayAsync(Property, pending.Id, new CheckPayment(TableCheckBilling.Cash), null));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Checks.PayAsync(Property, now.Id, new CheckPayment(TableCheckBilling.Cash), null));
    }

    /// <summary>
    /// Repartir de nuevo rehace las cuentas abiertas y no toca las cobradas:
    /// cada quien lo suyo da una cuenta por silla y los grupos juntan sillas.
    /// </summary>
    [Fact]
    public async Task Splitting_again_rebuilds_only_the_open_checks()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Sopa", 100m);
        var table = await ServedTableAsync(dish, seats: 4);

        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.Each));
        Assert.Equal(4, view.Checks.Count);
        Assert.Equal(4, view.Checks.Select(c => c.Code).Distinct().Count());

        view = await Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Cash, 10m), SeedIds.Reception);

        view = await Checks.SplitAsync(Property, table,
            new SplitRequest(SplitMode.Groups, Groups: new Dictionary<int, string> { [2] = "a", [3] = "b", [4] = "a" }));

        Assert.Equal(["Silla 1", "Grupo A", "Grupo B"], view.Checks.Select(c => c.Label));
        Assert.Equal([2, 4], view.Checks.Single(c => c.Label == "Grupo A").Seats);
        Assert.True(view.Checks[0].IsClosed);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.Groups, Groups: new Dictionary<int, string> { [2] = "a" })));
    }

    /// <summary>
    /// Con todo pagado la mesa queda libre: devuelve sus lugares, no admite más
    /// platillos ni se vuelve a sentar. Mientras falte una cuenta, sigue ocupada.
    /// </summary>
    [Fact]
    public async Task Paying_everything_releases_the_table_and_its_seats()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Birria", 100m);
        var table = await ServedTableAsync(dish, seats: 2);
        var free = (await Orders.RoomAsync(Property, _restaurant)).Free;
        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.Each));

        view = await Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Cash), SeedIds.Reception);
        Assert.Equal(TableStatus.Seated, view.Status);
        Assert.False(view.IsReleased);
        Assert.Equal(free, (await Orders.RoomAsync(Property, _restaurant)).Free);

        view = await Checks.PayAsync(Property, view.Checks[1].Id, new CheckPayment(TableCheckBilling.Cash), SeedIds.Reception);
        Assert.Equal(TableStatus.Released, view.Status);
        Assert.Equal(free + 2, (await Orders.RoomAsync(Property, _restaurant)).Free);
        Assert.True(Assert.Single(await Orders.TablesAsync(Property, _restaurant, DateOnly.FromDateTime(DateTime.Today))).IsReleased);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, table, 1, dish, 1, null, null));
        Assert.Equal(TableOrderStore.ReleasedMessage, refused.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.SeatAsync(Property, table));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.SetFlagsAsync(Property, table, 1, [DietFlag.Shellfish]));

        await using (var db = database.CreateContext())
            await db.RestaurantReservations.Where(r => r.Id == table).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, TableStatus.Seated));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, table, 1, dish, 1, null, null));
    }

    /// <summary>
    /// La mesa entra al historial al pagar lo último. El externo queda con su nombre y teléfono, y se corrigen; el hospedado se sienta con su estancia.
    /// </summary>
    [Fact]
    public async Task A_paid_table_moves_to_the_history_with_who_came()
    {
        await OpenShiftAsync();
        var history = new TableHistoryStore(new Factory(database));
        var dish = await DishAsync("Pozole", 150m);
        var stay = await BookAsync(BookingStatus.CheckedIn);
        Assert.Contains(await Orders.InHouseAsync(Property, _restaurant), g => g.BookingId == stay && g.People == 2 && g.Reserved is null);

        var reserved = new E.RestaurantReservation { Id = Guid.CreateVersion7(), RestaurantId = _restaurant, BookingId = stay, ReservationDate = DateOnly.FromDateTime(Evening.GetLocalNow().DateTime), TimeSlot = new(21, 0), PartySize = 4, GuestName = "Huésped", Status = TableStatus.Confirmed, CreatedAtUtc = DateTime.UtcNow };
        await using (var db = database.CreateContext())
        {
            db.Add(reserved);
            await db.SaveChangesAsync();
        }

        Assert.Equal(new ReservedTable(reserved.Id, new(21, 0), 4), (await Orders.InHouseAsync(Property, _restaurant)).Single(g => g.BookingId == stay).Reserved);
        await Orders.SeatAsync(Property, reserved.Id);
        Assert.Null((await Orders.InHouseAsync(Property, _restaurant)).Single(g => g.BookingId == stay).Reserved);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.WalkInAsync(Property, _restaurant, new(1, "Soto", "12")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.WalkInAsync(Property, _restaurant, new(1, null, null, Guid.NewGuid())));

        var outsider = await PaidAsync(new(1, "General", "55 1234 5678"));
        var guest = await PaidAsync(new(1, null, null, stay));

        await history.RenameAsync(Property, outsider, "Laura Soto", "5512345679");
        await Assert.ThrowsAsync<InvalidOperationException>(() => history.RenameAsync(Property, guest, "Otro", null));

        var rows = await history.ListAsync(Property, _restaurant, null, null);
        Assert.Equal(2, rows.Count);
        var row = rows.Single(r => r.Id == outsider);
        Assert.Equal(("Laura Soto", "5512345679", false, 150m, 15m), (row.GuestName, row.Phone, row.InHouse, row.Total, row.Tip));
        Assert.True(row.Matches(HistoryOrigin.External) && !row.Matches(HistoryOrigin.InHouse));
        Assert.True(rows.Single(r => r.Id == guest).InHouse);
        Assert.Empty(await history.ListAsync(Property, _restaurant, new DateOnly(2020, 1, 1), new DateOnly(2020, 1, 2)));

        async Task<Guid> PaidAsync(Arrival arrival)
        {
            var table = (await Orders.WalkInAsync(Property, _restaurant, arrival)).ReservationId;
            await Orders.AddLineAsync(Property, table, 1, dish, 1, null, null);
            await Orders.SendToKitchenAsync(Property, table);
            await Orders.ServeKitchenAsync(Property, table);
            Assert.DoesNotContain(await history.ListAsync(Property, _restaurant, null, null), r => r.Id == table);
            var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.One));
            await Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Cash, Tip: 15m), SeedIds.Reception);
            return table;
        }
    }

    /// <summary>
    /// Quien no se hospeda no tiene folio: su historial es el libro de Pagos. Cada cobro de mesa sale ahí con su cuenta y su restaurante, y junto con la propina suma lo mismo que la caja.
    /// </summary>
    [Fact]
    public async Task Table_charges_appear_in_payments_and_match_the_cash_box()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Tacos", 200m);
        var outsider = await ServedTableAsync(dish, seats: 1);
        var guest = await ServedTableAsync(dish, seats: 1, await BookAsync(BookingStatus.CheckedIn));

        foreach (var table in new[] { outsider, guest })
        {
            var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.One));
            await Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Cash, Tip: 20m), SeedIds.Reception);
        }

        var rows = (await new PaymentService(new Factory(database), null!, null!, null!, null!, null!).AllAsync())
            .Where(m => m.TableId == outsider || m.TableId == guest).ToList();

        Assert.Equal(4, rows.Count);
        Assert.All(rows.Where(m => m.TableId == outsider), m => Assert.Equal(PaymentSource.RestaurantExternal, m.Source));
        Assert.All(rows.Where(m => m.TableId == guest), m => Assert.Equal(PaymentSource.RestaurantGuest, m.Source));
        Assert.All(rows, m => Assert.True(m.BookingCode.StartsWith("CHK-") && m.GuestName == "Mesa de prueba" && m.UnitName.StartsWith("Terraza") && m.CanRefund == !m.IsTip));

        await using var db = database.CreateContext();
        Assert.Equal(await db.Payments.IgnoreQueryFilters().Where(p => p.CashShiftId == _shift).SumAsync(p => p.Amount), rows.Sum(m => m.SignedAmount));
        Assert.Equal((400m, 40m), (PaymentKpis.From(rows, 0m).NetCollected, PaymentKpis.From(rows, 0m).Tips));
    }

    /// <summary>
    /// La mesa de un hospedado se carga al folio: sube los servicios de su
    /// reserva y no deja cobro de consumo. La propina no va al folio; en
    /// efectivo, entra a la caja.
    /// </summary>
    [Fact]
    public async Task A_guest_table_charges_the_folio_and_leaves_the_tip_in_cash()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Rib eye", 650m);
        var booking = await BookAsync(BookingStatus.CheckedIn);
        var table = await ServedTableAsync(dish, seats: 2, booking);

        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.One));
        var check = Assert.Single(view.Checks);
        Assert.Equal(TableCheckBilling.Room, check.Billing);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Checks.PayAsync(Property, check.Id, new CheckPayment(TableCheckBilling.Room, 100m, TipByCard: true), null));

        view = await Checks.PayAsync(Property, check.Id, new CheckPayment(TableCheckBilling.Room, 100m), SeedIds.Reception);
        Assert.Equal(check.Code, view.Checks[0].ChargeReference);

        await using var db = database.CreateContext();
        var stay = await db.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == booking);
        Assert.Equal(1300m, stay.ServicesAmount);
        Assert.Equal(2000m + 1300m, stay.TotalAmount);
        Assert.Equal(0m, stay.PaidAmount);

        var tip = Assert.Single(await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == check.Id).ToListAsync());
        Assert.Equal(PaymentType.Tip, tip.PaymentType);
        Assert.Equal(PaymentProvider.Cash, tip.Provider);
    }

    /// <summary>
    /// Sin caja abierta no se cobra en la mesa: el dinero tiene que caer en un
    /// turno para que el corte lo vea.
    /// </summary>
    [Fact]
    public async Task Without_an_open_shift_the_table_cannot_be_charged()
    {

        var dish = await DishAsync("Postre", 90m);
        var table = await ServedTableAsync(dish, seats: 1);
        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.One));

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Cash), null));
        Assert.Contains("caja abierta", refused.Message);
    }

    /// <summary>
    /// El encargado reparte lo del día: sale de la caja como salida de
    /// efectivo, no pasa de lo que queda y el mismo comando no reparte dos veces.
    /// </summary>
    [Fact]
    public async Task The_manager_pays_out_the_day_tips_once_through_the_cash_register()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Pozole", 250m);
        var table = await ServedTableAsync(dish, seats: 2);
        var view = await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.Each));
        await Checks.PayAsync(Property, view.Checks[0].Id, new CheckPayment(TableCheckBilling.Pos, 40m, TipByCard: true), SeedIds.Reception);
        await Checks.PayAsync(Property, view.Checks[1].Id, new CheckPayment(TableCheckBilling.Cash, 20m), SeedIds.Reception);

        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeProvider.System.LocalTimeZone));
        var tips = await Tips.DayAsync(Property, day);
        Assert.Equal(40m, tips.Card);
        Assert.Equal(20m, tips.Cash);

        TipShare[] tooMuch = [new(SeedIds.Reception, "", 61m)];
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Tips.PayoutAsync(Property, day, TipPayoutMethod.Manual, tooMuch, Guid.NewGuid(), Manager));

        TipShare[] stranger = [new(Guid.NewGuid(), "", 10m)];
        var outsider = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Tips.PayoutAsync(Property, day, TipPayoutMethod.Manual, stranger, Guid.NewGuid(), Manager));
        Assert.Contains("activo en la propiedad", outsider.Message);

        TipShare[] yesterday = [new(SeedIds.Reception, "", 10m)];
        var late = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Tips.PayoutAsync(Property, day.AddDays(-1), TipPayoutMethod.Manual, yesterday, Guid.NewGuid(), Manager));
        Assert.Contains("de hoy", late.Message);

        var command = Guid.NewGuid();
        TipShare[] shares = [new(SeedIds.Reception, "", 35m), new(SeedIds.Management, "", 25m)];
        var payout = await Tips.PayoutAsync(Property, day, TipPayoutMethod.ByChecks, shares, command, Manager);
        var again = await Tips.PayoutAsync(Property, day, TipPayoutMethod.ByChecks, shares, command, Manager);

        Assert.Equal(payout.Id, again.Id);
        Assert.Equal(60m, payout.Total);
        Assert.Equal(0m, (await Tips.DayAsync(Property, day)).Remaining);

        var range = await Tips.RangeAsync(Property, TipRange.Earliest(day), day);
        Assert.Contains(range.Lines, l => l.CheckId == view.Checks[0].Id && l.Card == 40m);
        Assert.Contains(range.Payouts, p => p.Id == payout.Id && p.Shares.Count == 2);
        var tooOld = await Assert.ThrowsAsync<InvalidOperationException>(() => Tips.RangeAsync(Property, TipRange.Earliest(day).AddDays(-1), day));
        Assert.Contains("90 días", tooOld.Message);

        await using var db = database.CreateContext();
        var outflow = await db.CashOutflows.IgnoreQueryFilters().SingleAsync(o => o.Id == payout.CashOutflowId);
        Assert.Equal(TipPayoutStore.Concept, outflow.Concept);
        Assert.Equal(60m, outflow.Amount);
        Assert.Equal(_managerShift, outflow.CashShiftId);
        Assert.Equal(2, await db.TipPayoutShares.IgnoreQueryFilters().CountAsync(s => s.TipPayoutId == payout.Id));
    }

    /// <summary>
    /// Ocho cobros de la misma cuenta a la vez dejan uno, y ocho repartos distintos a la vez no pasan de las propinas del día.
    /// </summary>
    [Fact]
    public async Task Simultaneous_table_payments_and_payouts_move_the_money_once()
    {
        await OpenShiftAsync();
        var dish = await DishAsync("Tacos", 100m);
        var table = await ServedTableAsync(dish, seats: 1);
        var check = (await Checks.SplitAsync(Property, table, new SplitRequest(SplitMode.One))).Checks[0].Id;

        var pays = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Record.ExceptionAsync(() =>
            Checks.PayAsync(Property, check, new CheckPayment(TableCheckBilling.Cash, 10m), SeedIds.Reception)))));

        Assert.Single(pays, e => e is null);
        Assert.All(pays.Where(e => e is not null), e => Assert.IsType<InvalidOperationException>(e));

        var day = DateOnly.FromDateTime(DateTime.Now);
        var remaining = (await Tips.DayAsync(Property, day)).Remaining;
        TipShare[] shares = [new(SeedIds.Reception, "", remaining)];

        var payouts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Record.ExceptionAsync(() =>
            Tips.PayoutAsync(Property, day, TipPayoutMethod.Manual, shares, Guid.NewGuid(), Manager)))));

        Assert.Single(payouts, e => e is null);
        Assert.Equal(0m, (await Tips.DayAsync(Property, day)).Remaining);
    }

    /// <summary>
    /// Tres mesas sentadas se vuelven una: las sillas se numeran de corrido, cada platillo y alergia sigue con la suya y cada mesa conserva su cuenta y su folio.
    /// </summary>
    [Fact]
    public async Task Joining_seated_tables_keeps_each_dish_allergy_and_check_with_its_people()
    {
        var steak = await DishAsync("Rib eye", 500m);
        var stay = await BookAsync(BookingStatus.CheckedIn);
        var first = await ServedTableAsync(steak, 2);
        var second = await ServedTableAsync(steak, 4, stay);
        var third = (await Orders.WalkInAsync(Property, _restaurant, new(4, "Laura Vega"))).ReservationId;
        await Orders.SetFlagsAsync(Property, first, 0, [DietFlag.Nuts]);
        await Orders.SetFlagsAsync(Property, third, 1, [DietFlag.Shellfish]);

        var view = await Joins.JoinAsync(Property, [first, second, third], oneCheck: false);

        Assert.Equal((first, 10, "2,4,4"), (view.ReservationId, view.PartySize, view.TableSizes));
        Assert.Equal([1, 2, 3, 4, 5, 6], view.Lines.Select(l => l.Seat).Order());
        Assert.Equal([1, 2, 7], view.Flags.Keys.Order());
        Assert.Equal([DietFlag.Shellfish], view.Flags[7]);
        Assert.Equal(["Mesa A · Mesa de prueba", "Mesa B · Mesa de prueba"], view.Checks.Select(c => c.Label));
        Assert.Equal([1000m, 2000m], view.Checks.Select(c => c.Subtotal));
        Assert.Equal([TableCheckBilling.Pos, TableCheckBilling.Room], view.Checks.Select(c => c.Billing));

        var today = DateOnly.FromDateTime(Evening.GetLocalNow().DateTime);
        var summary = Assert.Single(await Orders.TablesAsync(Property, _restaurant, today));
        Assert.Equal((10, 10, 3), (summary.PartySize, summary.Seats.Count, summary.Tables.Count));
        Assert.Equal(10, (await Orders.RoomAsync(Property, _restaurant)).Seated);
        Assert.Equal(first, (await Orders.GetAsync(Property, third))!.ReservationId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.AddLineAsync(Property, third, 1, steak, 1, null, null));

        view = await Orders.AddLineAsync(Property, first, 4, steak, 1, null, null);
        Assert.Equal(view.Checks[1].Id, view.Lines.Single(l => l.State == TableLineState.Pending).CheckId);
        await Orders.SendToKitchenAsync(Property, first);
        await Orders.ServeKitchenAsync(Property, first);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Checks.PayAsync(Property, view.Checks[0].Id, new(TableCheckBilling.Room), null));
        Assert.Equal("Solo se carga al folio la mesa de un hospedado.", refused.Message);
        view = await Checks.PayAsync(Property, view.Checks[1].Id, new(TableCheckBilling.Room), null);
        Assert.False(view.IsReleased);

        await using var db = database.CreateContext();
        Assert.Equal(2500m, await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == stay).Select(b => b.ServicesAmount).SingleAsync());
    }

    /// <summary>
    /// En una sola cuenta no se adivina el folio si hay dos estancias. Lo que una silla ya pagó sigue pagado y con su número nuevo, y unas mesas juntas se pueden volver a juntar.
    /// </summary>
    [Fact]
    public async Task One_check_for_everyone_respects_what_was_already_paid()
    {
        await OpenShiftAsync();
        var steak = await DishAsync("Rib eye", 500m);
        var host = await ServedTableAsync(steak, 2, await BookAsync(BookingStatus.CheckedIn));
        var guest = await ServedTableAsync(steak, 2, await BookAsync(BookingStatus.CheckedIn));
        var split = await Checks.SplitAsync(Property, guest, new(SplitMode.Each));
        await Checks.PayAsync(Property, split.Checks[0].Id, new(TableCheckBilling.Cash), SeedIds.Reception);

        var view = await Joins.JoinAsync(Property, [host, guest], oneCheck: true);

        Assert.Equal(["Mesa completa", "Silla 3"], view.Checks.Select(c => c.Label).Order());
        Assert.Equal((2000m, 500m, 1500m), (view.Total, view.Paid, view.Due));
        var open = view.Checks.Single(c => !c.IsClosed);
        Assert.Equal((1500m, TableCheckBilling.Pos), (open.Subtotal, open.Billing));
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Checks.PayAsync(Property, open.Id, new(TableCheckBilling.Room), null));
        Assert.Equal(TableCheckStore.SeveralStaysMessage, refused.Message);

        var last = (await Orders.WalkInAsync(Property, _restaurant, new(3, "Pablo Méndez"))).ReservationId;
        view = await Joins.JoinAsync(Property, [last, host], oneCheck: false);
        Assert.Equal((last, 7, "3,2,2"), (view.ReservationId, view.PartySize, view.TableSizes));
        Assert.Equal([(1, 3), (4, 2), (6, 2)], view.Groups.Select(g => (g.FirstSeat, g.People)));
        Assert.Equal([4, 5, 6, 7], view.Lines.Select(l => l.Seat).Order());
        Assert.Equal((2000m, 500m), (view.Total, view.Paid));
        Assert.Equal(last, (await Orders.GetAsync(Property, guest))!.ReservationId);
    }

    /// <summary>Una mesa pagada, sin sentar o repetida no se junta, y nada cambia si se rechaza.</summary>
    [Fact]
    public async Task Tables_that_cannot_be_joined_are_refused()
    {
        await OpenShiftAsync();
        var steak = await DishAsync("Rib eye", 500m);
        var host = (await Orders.WalkInAsync(Property, _restaurant, new(4, "Ana Torres"))).ReservationId;
        var paid = await ServedTableAsync(steak, 1);
        var check = (await Checks.SplitAsync(Property, paid, new(SplitMode.One))).Checks[0];
        await Checks.PayAsync(Property, check.Id, new(TableCheckBilling.Cash), SeedIds.Reception);

        Assert.Equal(TableJoinStore.PaidMessage, (await Assert.ThrowsAsync<InvalidOperationException>(() => Joins.JoinAsync(Property, [host, paid], false))).Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Joins.JoinAsync(Property, [host, host], false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Joins.JoinAsync(Guid.NewGuid(), [host, paid], false));
        Assert.Equal((4, 0), ((await Orders.GetAsync(Property, host))!.PartySize, (await Orders.GetAsync(Property, host))!.Joined.Count));
    }

    /// <summary>Un grupo grande se sienta en varias mesas y se le pueden cambiar mientras no haya pagado.</summary>
    [Fact]
    public async Task A_large_group_arrives_to_several_tables()
    {
        var group = await Orders.WalkInAsync(Property, _restaurant, new(12, "Grupo Salgado", Tables: 4));
        Assert.Equal("3,3,3,3", group.TableSizes);

        Assert.Equal([6, 6], (await Joins.ArrangeAsync(Property, group.ReservationId, 2)).Tables);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Joins.ArrangeAsync(Property, group.ReservationId, 11));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Orders.WalkInAsync(Property, _restaurant, new(2, "Dos", Tables: 3)));

        var other = await Orders.WalkInAsync(Property, _restaurant, new(2, "Ana Torres"));
        await Joins.JoinAsync(Property, [group.ReservationId, other.ReservationId], false);
        Assert.Equal(TableJoinStore.JoinedMessage, (await Assert.ThrowsAsync<InvalidOperationException>(() => Joins.ArrangeAsync(Property, group.ReservationId, 3))).Message);
    }

    /// <summary>Dos meseros que juntan las mismas mesas en orden contrario no se bloquean: una entra y la otra se rechaza.</summary>
    [Fact]
    public async Task Crossed_joins_do_not_lose_people()
    {
        var one = (await Orders.WalkInAsync(Property, _restaurant, new(2, "Uno"))).ReservationId;
        var two = (await Orders.WalkInAsync(Property, _restaurant, new(3, "Dos"))).ReservationId;

        var results = await Task.WhenAll(Attempt([one, two]), Attempt([two, one]));

        Assert.Single(results, r => r);
        Assert.Equal(5, (await Orders.RoomAsync(Property, _restaurant)).Seated);

        async Task<bool> Attempt(Guid[] tables)
        {
            try { await Joins.JoinAsync(Property, tables, false); return true; }
            catch (InvalidOperationException) { return false; }
        }
    }

    /// <summary>Hoy a las 20:10, para que las pruebas no dependan de la hora en que corren.</summary>
    private static readonly FakeTimeProvider Evening = EveningClock();

    private static FakeTimeProvider EveningClock()
    {
        var zone = TimeProvider.System.LocalTimeZone;
        var evening = DateTime.SpecifyKind(DateTime.Today.AddHours(20).AddMinutes(10), DateTimeKind.Unspecified);
        var clock = new FakeTimeProvider(new DateTimeOffset(evening, zone.GetUtcOffset(evening)).ToUniversalTime());
        clock.SetLocalTimeZone(zone);
        return clock;
    }

    private TableOrderStore Orders => new(new Factory(database), Evening, NullLogger<TableOrderStore>.Instance);

    private (TableServiceDesk Desk, RecordedStaffAlerts Alerts, LiveFeed Live) Desk(Guid user)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], "test")) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        var cash = new CashShiftStore(new Factory(database), TimeProvider.System, NullLogger<CashShiftStore>.Instance);
        var alerts = new RecordedStaffAlerts();
        var live = new LiveFeed(NullLogger<LiveFeed>.Instance);

        return (new TableServiceDesk(Orders, Checks, Joins, Tips, new TableHistoryStore(new Factory(database)), cash, new Tenant(), new SessionUser(principal), principal,
            new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), alerts, live, TimeProvider.System), alerts, live);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => Property;
        public bool IsSuperAdmin => false;
    }

    private TableCheckStore Checks => new(new Factory(database), TimeProvider.System, NullLogger<TableCheckStore>.Instance);

    private TableJoinStore Joins => new(new Factory(database), Evening, NullLogger<TableJoinStore>.Instance);

    private TipPayoutStore Tips => new(new Factory(database),
        new CashShiftStore(new Factory(database), TimeProvider.System, NullLogger<CashShiftStore>.Instance),
        TimeProvider.System, NullLogger<TipPayoutStore>.Instance);

    private async Task<Guid> ServedTableAsync(Guid dish, int seats, Guid? booking = null)
    {
        var table = await Orders.WalkInAsync(Property, _restaurant, new(seats, "Mesa de prueba"));

        if (booking is { } bookingId)
        {
            await using var db = database.CreateContext();
            await db.RestaurantReservations.IgnoreQueryFilters().Where(r => r.Id == table.ReservationId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.BookingId, bookingId));
        }

        for (var seat = 1; seat <= seats; seat++)
            await Orders.AddLineAsync(Property, table.ReservationId, seat, dish, 1, null, null);

        await Orders.SendToKitchenAsync(Property, table.ReservationId);
        await Orders.ServeKitchenAsync(Property, table.ReservationId);
        return table.ReservationId;
    }

    private async Task<Guid> DishAsync(string name, decimal price, params DietTag[] tags) => await DishAsync(name, price, true, tags);

    private async Task<Guid> DishAsync(string name, decimal price, bool available, params DietTag[] tags)
    {
        await using var db = database.CreateContext();
        var dish = new E.Dish
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            RestaurantId = _restaurant,
            Name = name,
            CategoryId = DishTags.MainCourses.Id,
            Price = price,
            IsAvailableToday = available,
            CreatedAtUtc = DateTime.UtcNow,
            Tags = [.. tags.Select(t => new E.DishDietTag { Tag = t })]
        };

        db.Dishes.Add(dish);
        await db.SaveChangesAsync();
        return dish.Id;
    }

    private async Task<Guid> BookAsync(BookingStatus status)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            UnitId = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == Property).Select(u => u.Id).FirstAsync(),
            BookingCode = $"TBL-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = today.AddDays(400),
            CheckOut = today.AddDays(403),
            Adults = 2,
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

    /// <summary>Cierra las cajitas que dejaran otras pruebas y abre la de quien cobra y la del encargado.</summary>
    private async Task OpenShiftAsync()
    {
        await TestCashBoxes.CloseAllAsync(database);
        _shift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception);
        _managerShift = await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Management);
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }
}
