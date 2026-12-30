using AuraStay.Tests.Support.Fixtures;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// Los pedidos de servicio contra SQL Server: lo que las reglas puras no pueden probar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class GuestOrderStoreSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    /// <summary>Retira las estancias de la prueba que acaba de terminar.</summary>
    public Task DisposeAsync() => TestStays.RetireAsync(database);

    private static readonly Guid Property = SeedIds.Property;

    private static readonly CareCatalogItem[] Catalog =
    [
        new("food:1", "Desayuno continental", 120, CareFood.Category, "Cocina", "Carta"),
        new("assist:1", "Toallas extra", 0, ServiceTags.Assistance, "Limpieza", "Asistencia")
    ];

    /// <summary>
    /// Cada área lleva su responsable; se puede cambiar mientras el pedido siga abierto, y solo a alguien activo de la casa.
    /// </summary>
    [Fact]
    public async Task Each_area_has_its_own_responsible_while_the_order_is_open()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var draft = new CareOrderDraft
        {
            StayId = stay.Id, Quantities = new() { ["food:1"] = 1, ["assist:1"] = 2 }, Responsibles = new() { ["Cocina"] = SeedIds.Management }
        };
        var order = await Store().CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft, ServiceOrderChannel.Phone, SeedIds.Reception);

        Assert.Equal([("Cocina", (Guid?)SeedIds.Management), ("Limpieza", null)], order.Responsibles.OrderBy(r => r.Area));

        var (assigned, changed) = await Store().AssignAsync(Property, order.Id, "Limpieza", SeedIds.Reception);
        Assert.True(changed);
        Assert.Contains(("Limpieza", (Guid?)SeedIds.Reception), assigned.Responsibles);
        Assert.False((await Store().AssignAsync(Property, order.Id, "Limpieza", SeedIds.Reception)).Changed);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Store().AssignAsync(Property, order.Id, "Limpieza", Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store().AssignAsync(Property, order.Id, "Spa", SeedIds.Reception));

        await DeliverAsync(stay, order.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Store().AssignAsync(Property, order.Id, "Limpieza", null));
    }

    /// <summary>
    /// Entregar un pedido cargado al cuarto sube el folio en la misma operación.
    /// </summary>
    [Fact]
    public async Task Delivering_a_room_order_charges_the_folio()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 2);

        var delivery = await DeliverAsync(stay, order.Id);

        Assert.Equal(240m, delivery.Charged);
        Assert.Equal(order.Code, delivery.ChargeReference);
        Assert.Null(delivery.PaymentId);

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);

        Assert.Equal(240m, booking.ServicesAmount);
        Assert.Equal(TestStays.StayTotal + 240m, booking.TotalAmount);
        Assert.Equal(0m, booking.PaidAmount);
        Assert.Equal(ServiceOrderState.Delivered, row.State);
        Assert.Equal(order.Code, row.ChargeReference);
        Assert.False(await db.Payments.AnyAsync(p => p.BookingId == stay.Id));
    }

    /// <summary>
    /// Cobrar al entregar escribe el pago y lo une al pedido.
    /// </summary>
    [Fact]
    public async Task Collecting_on_delivery_records_the_payment_and_links_it()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 1, billing: CareBilling.OnDelivery);

        var delivery = await DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.Cash, null));

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var payment = await db.Payments.SingleAsync(p => p.BookingId == stay.Id);
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);

        Assert.Equal(120m, booking.ServicesAmount);
        Assert.Equal(120m, booking.PaidAmount);
        Assert.Equal(120m, payment.Amount);
        Assert.Equal(PaymentProvider.Cash, payment.Provider);
        Assert.Equal(PaymentStatus.Succeeded, payment.Status);
        Assert.Equal(payment.Id, row.PaymentId);
        Assert.Equal(payment.Id, delivery.PaymentId);
    }

    /// <summary>
    /// Una cortesía se entrega sin tocar el folio.
    /// </summary>
    [Fact]
    public async Task A_free_order_is_delivered_without_a_charge()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, towels: 2);

        var delivery = await DeliverAsync(stay, order.Id);

        Assert.Equal(0m, delivery.Charged);
        Assert.Null(delivery.ChargeReference);

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);

        Assert.Equal(0m, booking.ServicesAmount);
        Assert.Equal(TestStays.StayTotal, booking.TotalAmount);
    }

    /// <summary>
    /// Si la reserva cambió mientras se entregaba, no queda nada escrito.
    /// </summary>
    [Fact]
    public async Task A_delivery_that_loses_the_booking_race_writes_nothing()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 1, billing: CareBilling.OnDelivery);
        await StartAsync(stay, order.Id);

        var touchBooking = new BeforeSaveInterceptor(async () =>
        {
            await using var other = database.CreateContext();
            await other.Bookings.Where(b => b.Id == stay.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.SpecialRequests, "Cambio de recepción"));
        });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.Cash, null), skipStart: true,
                interceptors: [touchBooking]));

        Assert.Contains("Alguien más movió", error.Message);

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);

        Assert.Equal(ServiceOrderState.InProgress, row.State);
        Assert.Null(row.ChargeReference);
        Assert.Null(row.PaymentId);
        Assert.Equal(0m, booking.ServicesAmount);
        Assert.Equal(0m, booking.PaidAmount);
        Assert.False(await db.Payments.AnyAsync(p => p.BookingId == stay.Id));
    }

    /// <summary>
    /// Dos recepciones entregando el mismo pedido: se cobra una vez.
    /// </summary>
    [Fact]
    public async Task Two_receptions_delivering_the_same_order_charge_it_once()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 2, billing: CareBilling.OnDelivery);
        await StartAsync(stay, order.Id);

        var otherReception = new BeforeSaveInterceptor(() =>
            DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.PosTerminal, "T-1"), skipStart: true));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.Cash, null), skipStart: true,
                interceptors: [otherReception]));

        Assert.Contains("Alguien más movió", error.Message);

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var payment = await db.Payments.SingleAsync(p => p.BookingId == stay.Id);

        Assert.Equal(240m, booking.ServicesAmount);
        Assert.Equal(TestStays.StayTotal + 240m, booking.TotalAmount);
        Assert.Equal(240m, booking.PaidAmount);
        Assert.Equal(PaymentProvider.PosTerminal, payment.Provider);
    }

    /// <summary>
    /// Una reserva cancelada no tiene folio: el pedido no se entrega.
    /// </summary>
    [Fact]
    public async Task An_order_of_a_cancelled_booking_cannot_be_delivered()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 1);
        await StartAsync(stay, order.Id);

        await using (var other = database.CreateContext())
        {
            await other.Bookings.Where(b => b.Id == stay.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Cancelled));
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverAsync(stay, order.Id, skipStart: true));

        await using var db = database.CreateContext();
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);

        Assert.Equal(ServiceOrderState.InProgress, row.State);
        Assert.Equal(0m, booking.ServicesAmount);
    }

    /// <summary>
    /// Anular una entrega cargada al cuarto retira el cargo del folio.
    /// </summary>
    [Fact]
    public async Task Reversing_a_room_delivery_removes_the_charge()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 2);
        await DeliverAsync(stay, order.Id);

        var reversed = await ReverseAsync(order.Id, "Desayuno frío; se devuelve");

        Assert.Equal(CareState.Reversed, reversed.State);

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);

        Assert.Equal(0m, booking.ServicesAmount);
        Assert.Equal(TestStays.StayTotal, booking.TotalAmount);
        Assert.Equal(ServiceOrderState.Reversed, row.State);
        Assert.Equal(order.Code, row.ChargeReference);
        Assert.Equal(SeedIds.Management, row.ReversedByUserId);
        Assert.Null(row.RefundPaymentId);
    }

    /// <summary>
    /// Anular una entrega cobrada reembolsa por el mismo canal, en la misma operación.
    /// </summary>
    [Fact]
    public async Task Reversing_a_collected_delivery_refunds_it()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 1, billing: CareBilling.OnDelivery);
        var delivery = await DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.Cash, null));

        await ReverseAsync(order.Id, "Cobrado por error");

        await using var db = database.CreateContext();
        var booking = await db.Bookings.SingleAsync(b => b.Id == stay.Id);
        var original = await db.Payments.SingleAsync(p => p.Id == delivery.PaymentId);
        var refund = await db.Payments.SingleAsync(p => p.RefundsPaymentId == delivery.PaymentId);
        var row = await db.ServiceOrders.SingleAsync(o => o.Id == order.Id);

        Assert.Equal(0m, booking.ServicesAmount);
        Assert.Equal(0m, booking.PaidAmount);
        Assert.Equal(TestStays.StayTotal, booking.TotalAmount);
        Assert.Equal(PaymentStatus.Refunded, original.Status);
        Assert.Equal(PaymentType.Refund, refund.PaymentType);
        Assert.Equal(PaymentProvider.Cash, refund.Provider);
        Assert.Equal(120m, refund.Amount);
        Assert.Equal(refund.Id, row.RefundPaymentId);
    }

    /// <summary>
    /// Solo se anula lo entregado con cargo.
    /// </summary>
    [Fact]
    public async Task Only_a_charged_delivery_can_be_reversed()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var pending = await PlaceAsync(stay, breakfasts: 1);
        var courtesy = await PlaceAsync(stay, towels: 1);
        await DeliverAsync(stay, courtesy.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => ReverseAsync(pending.Id, "Error"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ReverseAsync(courtesy.Id, "Error"));

        await using var db = database.CreateContext();
        Assert.False(await db.ServiceOrders.AnyAsync(o => o.BookingId == stay.Id && o.State == ServiceOrderState.Reversed));
    }

    /// <summary>
    /// Dos personas anulando la misma entrega devuelven el dinero una vez.
    /// </summary>
    [Fact]
    public async Task Two_reversals_of_the_same_delivery_refund_once()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var order = await PlaceAsync(stay, breakfasts: 1, billing: CareBilling.OnDelivery);
        var delivery = await DeliverAsync(stay, order.Id, new CareCollection(PaymentProvider.Cash, null));

        var otherFirst = new BeforeSaveInterceptor(() => ReverseAsync(order.Id, "Queja del huésped"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ReverseAsync(order.Id, "Queja del huésped", [otherFirst]));

        await using var db = database.CreateContext();
        Assert.Equal(1, await db.Payments.CountAsync(p => p.RefundsPaymentId == delivery.PaymentId));
        Assert.Equal(0m, (await db.Bookings.SingleAsync(b => b.Id == stay.Id)).ServicesAmount);
    }

    /// <summary>
    /// El mismo envío dos veces deja un pedido, y avisa una vez.
    /// </summary>
    [Fact]
    public async Task Repeating_a_command_returns_the_same_order_and_notifies_once()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var command = Guid.NewGuid();
        var placed = 0;
        var broadcaster = new RecordingBroadcaster();

        var first = await PlaceAsync(stay, breakfasts: 1, command: command, onPlaced: () => placed++, broadcaster: broadcaster);
        var second = await PlaceAsync(stay, breakfasts: 1, command: command, onPlaced: () => placed++, broadcaster: broadcaster);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, placed);
        Assert.Single(broadcaster.Events, e => e.Kind == ChatEventKind.OrderPlaced);
        Assert.Equal(1, await CountOrdersAsync(stay));
    }

    /// <summary>
    /// Dos envíos iguales a la vez: el índice único decide, y el perdedor
    /// devuelve el pedido del ganador.
    /// </summary>
    [Fact]
    public async Task Two_identical_commands_at_once_leave_one_order()
    {
        var stay = await TestStays.CheckedInAsync(database);
        var command = Guid.NewGuid();
        var placed = 0;
        CareOrderRow? winner = null;

        var sameCommandFirst = new BeforeSaveInterceptor(async () =>
            winner = await PlaceAsync(stay, breakfasts: 1, command: command, onPlaced: () => placed++));

        var loser = await PlaceAsync(stay, breakfasts: 1, command: command, onPlaced: () => placed++,
            interceptors: [sameCommandFirst]);

        Assert.NotNull(winner);
        Assert.Equal(winner.Id, loser.Id);
        Assert.Equal(1, placed);
        Assert.Equal(1, await CountOrdersAsync(stay));
    }

    /// <summary>
    /// Dos pedidos distintos a la vez no comparten folio.
    /// </summary>
    [Fact]
    public async Task Two_different_orders_at_once_get_different_codes()
    {
        var stay = await TestStays.CheckedInAsync(database);
        CareOrderRow? other = null;

        var anotherOrderFirst = new BeforeSaveInterceptor(async () =>
            other = await PlaceAsync(stay, breakfasts: 1));

        var mine = await PlaceAsync(stay, breakfasts: 2, interceptors: [anotherOrderFirst]);

        Assert.NotNull(other);
        Assert.NotEqual(other.Code, mine.Code);
        Assert.NotEqual(other.Id, mine.Id);
        Assert.Equal(2, await CountOrdersAsync(stay));
    }

    private GuestOrderStore Store(IChatBroadcaster? broadcaster = null, IInterceptor[]? interceptors = null) =>
        new(new SqlContextFactory(database, interceptors ?? []), broadcaster ?? new RecordingBroadcaster(), TimeProvider.System, NullLogger<GuestOrderStore>.Instance);

    private async Task<CareOrderRow> PlaceAsync(InHouseStay stay, int breakfasts = 0, int towels = 0,
        CareBilling billing = CareBilling.Room, Guid? command = null, Action? onPlaced = null,
        IChatBroadcaster? broadcaster = null, IInterceptor[]? interceptors = null)
    {
        var draft = new CareOrderDraft { StayId = stay.Id, Billing = billing };
        if (breakfasts > 0) draft.Quantities["food:1"] = breakfasts;
        if (towels > 0) draft.Quantities["assist:1"] = towels;

        return await Store(broadcaster, interceptors).CreateAsync(Property, stay, command ?? Guid.NewGuid(), Catalog, draft,
            ServiceOrderChannel.Phone, SeedIds.Reception,
            onPlaced is null ? null : _ => { onPlaced(); return Task.CompletedTask; });
    }

    private async Task StartAsync(InHouseStay stay, Guid orderId)
    {
        await Store().AdvanceAsync(Property, stay, orderId, CareState.Received, confirmed: false, SeedIds.Reception);
    }

    private async Task<CareDelivery> DeliverAsync(InHouseStay stay, Guid orderId, CareCollection? collection = null,
        bool skipStart = false, IInterceptor[]? interceptors = null)
    {
        if (!skipStart) await StartAsync(stay, orderId);
        await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception);

        return await Store(interceptors: interceptors).AdvanceAsync(Property, stay, orderId, CareState.InProgress, confirmed: true,
            SeedIds.Reception, collection);
    }

    private async Task<CareOrderRow> ReverseAsync(Guid orderId, string reason, IInterceptor[]? interceptors = null)
    {
        await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Management);
        return await Store(interceptors: interceptors).ReverseAsync(Property, orderId, reason, SeedIds.Management);
    }

    private async Task<int> CountOrdersAsync(InHouseStay stay)
    {
        await using var db = database.CreateContext();
        return await db.ServiceOrders.CountAsync(o => o.BookingId == stay.Id);
    }

    /// <summary>Guarda lo que se repartió, para contar avisos.</summary>
    private sealed class RecordingBroadcaster : IChatBroadcaster
    {
        public List<ChatEvent> Events { get; } = [];

        public IDisposable Subscribe(Func<ChatEvent, bool> filter, Func<ChatEvent, Task> handler) =>
            throw new NotSupportedException();

        public Task PublishAsync(ChatEvent chatEvent)
        {
            lock (Events) Events.Add(chatEvent);
            return Task.CompletedTask;
        }
    }
}
