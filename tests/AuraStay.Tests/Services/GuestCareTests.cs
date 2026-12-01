using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Services;

public sealed class GuestCareTests
{
    private static async Task<(GuestCareMockService Store, FakeTimeProvider Clock)> CreateAsync()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.Local);
        var service = new GuestCareMockService(new MenuMockService(), new BookingMockService(), clock);
        await service.InitializeAsync();
        return (service, clock);
    }
    private static CareOrderDraft Draft(CareSnapshot snapshot, CareBilling billing = CareBilling.Room) => new()
    {
        StayId = snapshot.Conversations[0].Stay.Id, Billing = billing,
        Quantities = new() { [snapshot.Catalog.First(x => x.Key.StartsWith("addon:Masaje")).Key] = 1 }
    };

    [Fact]
    public async Task The_seed_has_the_requested_guest_mixed_order_and_silent_assistance()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync();
        var roberto = Assert.Single(snapshot.Conversations, x => x.Stay.Guest == "Roberto Méndez");
        Assert.Equal("4829", roberto.Stay.Pin);
        var order = Assert.Single(snapshot.Orders, x => x.Code == "SRV-0142");
        Assert.Equal(3, order.Lines.Count);
        Assert.Contains(order.Lines, x => x.Name == "Masaje relajante 60 min");
        Assert.Contains(order.Lines, x => x.Name.StartsWith("Agua de"));
        Assert.Contains(snapshot.Orders, x => x.Notes.Contains("Dejar en la puerta"));
        Assert.Equal(3, snapshot.Kpis.ActiveOrders);
        Assert.Equal(4, snapshot.Kpis.ResponseMinutes);
    }

    [Fact]
    public async Task Catalog_prices_come_from_the_existing_menu_and_addon_sources()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync();
        var menu = new MenuMockService();
        foreach (var venue in (await menu.VenuesAsync()).Where(x => x.IsActive))
            foreach (var dish in (await menu.DishesAsync(venue.Id)).Where(x => x.IsAvailableToday))
                Assert.Contains(snapshot.Catalog, x => x.Name == dish.Name && x.Price == dish.Price);
        Assert.Equal(1200m, snapshot.Catalog.Single(x => x.Key == "addon:Masaje en suite").Price);
        Assert.Equal(snapshot.Catalog.Count, snapshot.Catalog.Select(x => x.Key).Distinct().Count());
    }

    [Fact]
    public async Task Reading_one_conversation_does_not_clear_another_guests_messages()
    {
        var (store, _) = await CreateAsync(); var before = await store.GetSnapshotAsync();
        await store.MarkReadAsync(before.Conversations[0].Stay.Id);
        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Kpis.UnreadConversations - 1, after.Kpis.UnreadConversations);
        Assert.Equal(0, after.Conversations[0].Unread);
        Assert.True(after.Conversations[1].Unread > 0);
    }

    [Fact]
    public async Task Closing_all_restaurants_does_not_break_the_care_inbox_or_invent_dishes()
    {
        var menu = new MenuMockService();
        foreach (var venue in await menu.VenuesAsync()) await menu.ToggleVenueAsync(venue.Id, false);
        var store = new GuestCareMockService(menu, new BookingMockService());
        await store.InitializeAsync();
        var snapshot = await store.GetSnapshotAsync();
        Assert.DoesNotContain(snapshot.Catalog, x => x.Category == CareCategory.Food);
        Assert.DoesNotContain(snapshot.Orders.SelectMany(x => x.Lines), x => x.Category == CareCategory.Food);
        Assert.NotEmpty(snapshot.Conversations);
    }

    [Fact]
    public async Task Internal_notes_never_enter_the_portal_transcript_or_response_metric()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var stay = snapshot.Conversations[0].Stay;
        await store.SendAsync(stay.Id, "Nota confidencial de recepción", true);
        var messages = await store.GetPortalMessagesAsync(stay.Id, stay.Pin);
        Assert.DoesNotContain(messages, x => x.Kind == CareMessageKind.Internal || x.Text.Contains("confidencial"));
        Assert.Equal(snapshot.Kpis.ResponseMinutes, (await store.GetSnapshotAsync()).Kpis.ResponseMinutes);
    }

    [Fact]
    public async Task A_guest_message_requires_its_own_active_pin()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var stay = snapshot.Conversations[0].Stay;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReceiveGuestAsync(stay.Id, snapshot.Conversations[1].Stay.Pin, "Hola"));
        await store.ReceiveGuestAsync(stay.Id, stay.Pin, "Necesito ayuda");
        Assert.Contains((await store.GetSnapshotAsync()).Conversations[0].Messages, x => x.Text == "Necesito ayuda" && !x.Read);
    }

    [Fact]
    public async Task Rotating_a_pin_revokes_the_old_pin_without_changing_another_stay()
    {
        var (store, _) = await CreateAsync(); var before = await store.GetSnapshotAsync(); var stay = before.Conversations[0].Stay;
        var pin = await store.RegeneratePinAsync(stay.Id);
        Assert.NotEqual(stay.Pin, pin); Assert.Matches("^[0-9]{4}$", pin);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetPortalMessagesAsync(stay.Id, stay.Pin));
        await store.GetPortalMessagesAsync(stay.Id, pin);
        Assert.Equal(before.Conversations[1].Stay.Pin, (await store.GetSnapshotAsync()).Conversations[1].Stay.Pin);
    }

    [Fact]
    public async Task Pins_expire_at_checkout_time_even_without_a_manual_checkout()
    {
        var (store, clock) = await CreateAsync(); var stay = (await store.GetSnapshotAsync()).Conversations[0].Stay;
        clock.SetUtcNow(stay.CheckoutAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReceiveGuestAsync(stay.Id, stay.Pin, "Hola"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetPortalMessagesAsync(stay.Id, stay.Pin));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SendAsync(stay.Id, "Hola", false));
    }

    [Fact]
    public async Task Checking_out_revokes_the_pin_immediately()
    {
        var (store, _) = await CreateAsync(); var stay = (await store.GetSnapshotAsync()).Conversations[0].Stay;
        await store.CheckoutAsync(stay.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.GetPortalMessagesAsync(stay.Id, stay.Pin));
        Assert.False((await store.GetSnapshotAsync()).Conversations[0].Stay.CheckedIn);
    }

    [Fact]
    public async Task A_phone_order_records_the_call_and_notifies_the_responsible_area()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync();
        var order = await store.CreateOrderAsync(Draft(snapshot));
        var conversation = (await store.GetSnapshotAsync()).Conversations[0];
        Assert.Contains(conversation.Messages, x => x.Kind == CareMessageKind.Phone && x.Text.Contains("Ext. 0"));
        Assert.Contains(conversation.Messages, x => x.OrderId == order.Id);
        Assert.Contains(conversation.Messages, x => x.Kind == CareMessageKind.Internal && x.Text.Contains("Spa"));
    }

    [Fact]
    public async Task An_order_with_a_price_cannot_be_given_away_by_changing_its_billing()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateOrderAsync(Draft(snapshot, CareBilling.Free)));
        Assert.Equal(snapshot.Orders.Count, (await store.GetSnapshotAsync()).Orders.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public async Task Quantities_outside_the_allowed_range_are_rejected(int count)
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var draft = Draft(snapshot);
        draft.Quantities[draft.Quantities.Keys.Single()] = count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateOrderAsync(draft));
    }

    [Fact]
    public async Task Forged_catalog_keys_and_empty_orders_are_rejected()
    {
        var (store, _) = await CreateAsync(); var draft = Draft(await store.GetSnapshotAsync());
        draft.Quantities = new() { ["forged-item"] = 1 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateOrderAsync(draft));
        draft.Quantities.Clear();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateOrderAsync(draft));
    }

    [Fact]
    public async Task Delivering_a_paid_order_requires_confirmation_and_charges_only_once()
    {
        var (store, _) = await CreateAsync(); var before = await store.GetSnapshotAsync();
        var order = await store.CreateOrderAsync(Draft(before));
        await store.AdvanceAsync(order.Id, CareState.Received);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(order.Id, CareState.InProgress));
        await store.AdvanceAsync(order.Id, CareState.InProgress, true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(order.Id, CareState.InProgress, true));
        var after = await store.GetSnapshotAsync();
        Assert.Single(after.Charges, x => x.OrderId == order.Id);
        Assert.Equal(before.Kpis.RoomCharges + order.Total, after.Kpis.RoomCharges);
        Assert.NotNull(after.Orders.Single(x => x.Id == order.Id).ChargeReference);
    }

    [Fact]
    public async Task Collection_on_delivery_does_not_create_a_room_charge()
    {
        var (store, _) = await CreateAsync(); var before = await store.GetSnapshotAsync();
        var order = await store.CreateOrderAsync(Draft(before, CareBilling.OnDelivery));
        await store.AdvanceAsync(order.Id, CareState.Received);
        await store.AdvanceAsync(order.Id, CareState.InProgress, true);
        Assert.Equal(before.Kpis.RoomCharges, (await store.GetSnapshotAsync()).Kpis.RoomCharges);
        Assert.DoesNotContain((await store.GetSnapshotAsync()).Charges, x => x.OrderId == order.Id);
    }

    [Fact]
    public async Task Free_assistance_is_delivered_without_creating_a_payment()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync();
        var draft = Draft(snapshot); draft.Quantities = new() { [snapshot.Catalog.First(x => x.Name == "Toallas").Key] = 2 };
        var order = await store.CreateOrderAsync(draft);
        Assert.Equal(CareBilling.Free, order.Billing);
        await store.AdvanceAsync(order.Id, CareState.Received); await store.AdvanceAsync(order.Id, CareState.InProgress);
        Assert.DoesNotContain((await store.GetSnapshotAsync()).Charges, x => x.OrderId == order.Id);
    }

    [Fact]
    public async Task Scheduled_delivery_waits_for_its_time_and_stays_inside_the_stay()
    {
        var (store, clock) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var draft = Draft(snapshot);
        draft.Scheduled = true; draft.ScheduledAt = clock.GetLocalNow().DateTime.AddHours(1);
        var order = await store.CreateOrderAsync(draft); await store.AdvanceAsync(order.Id, CareState.Received);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(order.Id, CareState.InProgress, true));
        clock.Advance(TimeSpan.FromHours(1)); await store.AdvanceAsync(order.Id, CareState.InProgress, true);
        draft.ScheduledAt = snapshot.Conversations[0].Stay.CheckoutAt.LocalDateTime;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateOrderAsync(draft));
    }

    [Fact]
    public async Task Cancelled_and_delivered_orders_cannot_be_delivered_or_cancelled_again()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var order = snapshot.Orders.First(x => x.Active);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CancelAsync(order.Id, " "));
        await store.CancelAsync(order.Id, "Lo solicitó el huésped");
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AdvanceAsync(order.Id, CareState.Cancelled));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CancelAsync(order.Id, "Otra vez"));
        var delivered = snapshot.Orders.First(x => x.State == CareState.Delivered);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CancelAsync(delivered.Id, "Otra vez"));
    }

    [Fact]
    public async Task Mixed_orders_match_both_categories_and_free_text()
    {
        var (store, _) = await CreateAsync(); var snapshot = await store.GetSnapshotAsync(); var order = snapshot.Orders.Single(x => x.Code == "SRV-0142"); var stay = snapshot.Conversations[0].Stay;
        Assert.True(new CareFilter { Category = "Food", Search = "Roberto" }.Matches(order, stay));
        Assert.True(new CareFilter { Category = "Spa", Search = "Masaje" }.Matches(order, stay));
        Assert.False(new CareFilter { State = "Delivered" }.Matches(order, stay));
    }

    [Fact]
    public async Task Empty_or_oversized_messages_are_rejected_and_invisible_characters_removed()
    {
        var (store, _) = await CreateAsync(); var stay = (await store.GetSnapshotAsync()).Conversations[0].Stay;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SendAsync(stay.Id, " ", false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SendAsync(stay.Id, new string('x', 1001), false));
        await store.SendAsync(stay.Id, "Hola\u200B huésped", false);
        Assert.DoesNotContain((await store.GetSnapshotAsync()).Conversations[0].Messages.Last().Text, x => x == '\u200B');
    }
}
