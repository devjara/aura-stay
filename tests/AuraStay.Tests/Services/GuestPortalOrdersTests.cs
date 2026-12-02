using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Services;

public sealed class GuestPortalOrdersTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero));
    public GuestPortalOrdersTests() => _clock.SetLocalTimeZone(TimeZoneInfo.Local);
    private static readonly Guid Property = Guid.NewGuid();
    private static readonly CareCatalogItem[] Catalog = [new("food:1", "Alimento", 120, CareCategory.Food, "Cocina", "Carta"), new("assist:1", "Toallas", 0, CareCategory.Assistance, "Limpieza", "Asistencia")];
    private InHouseStay Stay => new(Guid.NewGuid(), "Unidad 04", "Huésped", "AUR-REAL-123", new(2026, 12, 1), new(2026, 12, 4), _clock.GetUtcNow().AddDays(2), "");
    private static CareOrderDraft Draft(InHouseStay stay) => new() { StayId = stay.Id, Quantities = new() { ["food:1"] = 2 } };
    private GuestOrderMemoryStore Store() => new(new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance), _clock);

    [Fact]
    public async Task A_portal_order_uses_the_real_booking_and_server_catalog_without_creating_a_charge()
    {
        var store = Store(); var stay = Stay;
        var order = await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay));
        Assert.Equal(stay.Id, order.StayId); Assert.Equal(240m, order.Total);
        Assert.Equal(CareChannel.Portal, order.Channel); Assert.Equal(CareBilling.Room, order.Billing);
        Assert.Null(order.ChargeReference); Assert.Equal(CareState.Received, order.State);
        Assert.Single(await store.GetAsync(Property, [stay.Id]));
    }

    [Fact]
    public async Task Retrying_the_same_command_returns_one_order_and_one_notification()
    {
        var broadcaster = new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance);
        var count = 0; using var subscription = broadcaster.Subscribe(_ => true, _ => { count++; return Task.CompletedTask; });
        var store = new GuestOrderMemoryStore(broadcaster, _clock); var stay = Stay; var command = Guid.NewGuid();
        var first = await store.CreateAsync(Property, stay, command, Catalog, Draft(stay));
        var second = await store.CreateAsync(Property, stay, command, Catalog, Draft(stay));
        Assert.Equal(first.Id, second.Id); Assert.Equal(1, count);
        Assert.Single(await store.GetAsync(Property, [stay.Id]));
    }

    [Fact]
    public async Task Orders_are_isolated_by_property_and_booking()
    {
        var store = Store(); var stay = Stay;
        await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay));
        Assert.Empty(await store.GetAsync(Guid.NewGuid(), [stay.Id]));
        Assert.Empty(await store.GetAsync(Property, [Guid.NewGuid()]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public async Task Invalid_quantities_leave_the_store_empty(int quantity)
    {
        var store = Store(); var stay = Stay; var draft = Draft(stay); draft.Quantities["food:1"] = quantity;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft));
        Assert.Empty(await store.GetAsync(Property, [stay.Id]));
    }

    [Fact]
    public async Task Unknown_catalog_keys_and_mismatched_bookings_are_rejected()
    {
        var store = Store(); var stay = Stay; var draft = Draft(stay); draft.Quantities = new() { ["unknown"] = 1 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft));
        draft = Draft(stay); draft.StayId = Guid.NewGuid();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft));
    }

    [Fact]
    public async Task Expired_or_closed_stays_cannot_submit_orders()
    {
        var store = Store(); var stay = Stay with { CheckoutAt = _clock.GetUtcNow() };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay)));
        stay = Stay with { CheckedIn = false };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay)));
    }

    [Fact]
    public async Task Assistance_is_free_and_delivery_does_not_create_a_room_charge()
    {
        var store = Store(); var stay = Stay; var draft = Draft(stay); draft.Quantities = new() { ["assist:1"] = 2 };
        var order = await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft);
        await store.AdvanceAsync(Property, stay, order.Id, CareState.Received, false);
        await store.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, false);
        var delivered = Assert.Single(await store.GetAsync(Property, [stay.Id]));
        Assert.Equal(CareBilling.Free, delivered.Billing); Assert.Equal(0m, delivered.Total);
        Assert.Equal(CareState.Delivered, delivered.State); Assert.Null(delivered.ChargeReference);
    }

    [Fact]
    public async Task State_changes_require_current_state_confirmation_and_the_same_property()
    {
        var store = Store(); var stay = Stay; var order = await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(Guid.NewGuid(), stay, order.Id, CareState.Received, false));
        await store.AdvanceAsync(Property, stay, order.Id, CareState.Received, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(Property, stay, order.Id, CareState.Received, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, false));
        await store.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, true);
        Assert.Null(Assert.Single(await store.GetAsync(Property, [stay.Id])).ChargeReference);
    }

    [Fact]
    public async Task Scheduling_must_be_in_the_future_before_checkout_and_prevent_early_delivery()
    {
        var store = Store(); var stay = Stay; var draft = Draft(stay); draft.Scheduled = true;
        draft.ScheduledAt = _clock.GetLocalNow().DateTime.AddMinutes(-1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft));
        draft.ScheduledAt = stay.CheckoutAt.LocalDateTime;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft));
        draft.ScheduledAt = _clock.GetLocalNow().DateTime.AddHours(1);
        var order = await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, draft);
        await store.AdvanceAsync(Property, stay, order.Id, CareState.Received, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, true));
    }

    [Fact]
    public async Task Cancellation_requires_a_reason_and_cannot_be_repeated()
    {
        var store = Store(); var stay = Stay; var order = await store.CreateAsync(Property, stay, Guid.NewGuid(), Catalog, Draft(stay));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CancelAsync(Property, order.Id, " "));
        await store.CancelAsync(Property, order.Id, "Ya no es necesario");
        Assert.Equal(CareState.Cancelled, Assert.Single(await store.GetAsync(Property, [stay.Id])).State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CancelAsync(Property, order.Id, "Otra vez"));
    }
}
