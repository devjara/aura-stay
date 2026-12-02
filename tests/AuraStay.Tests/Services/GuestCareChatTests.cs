using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Services;

/// <summary>Reglas del chat de Atención al huésped (guestcarechat.md).</summary>
public sealed class GuestCareChatTests
{
    private static readonly Guid Property = Guid.NewGuid();
    private static readonly Guid Booking = Guid.NewGuid();
    private static readonly DateTime T0 = new(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);

    private static StoredMessage Message(ChatAuthor author, int minute, bool isInternal = false, Guid? booking = null, string body = "Hola") =>
        new(Guid.NewGuid(), Property, booking ?? Booking, author, isInternal, null, author == ChatAuthor.Staff ? "Recepción" : "", body, T0.AddMinutes(minute));

    // ──────────────────────────────── mensajes ───────────────────────────────

    [Fact]
    public void A_blank_message_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => ChatRules.CleanBody("   "));
        Assert.Throws<InvalidOperationException>(() => ChatRules.CleanBody(null));
    }

    /// <summary>Se rechaza, no se recorta: el huésped tiene que saber que no llegó entero.</summary>
    [Fact]
    public void A_message_over_the_limit_is_rejected_not_truncated()
    {
        Assert.Throws<InvalidOperationException>(() => ChatRules.CleanBody(new string('a', ChatRules.MaxBody + 1)));
        var exact = string.Concat(Enumerable.Repeat("abcd", ChatRules.MaxBody / 4));
        Assert.Equal(ChatRules.MaxBody, ChatRules.CleanBody(exact).Length);
    }

    [Fact]
    public void A_message_is_trimmed()
    {
        Assert.Equal("Necesito toallas", ChatRules.CleanBody("  Necesito toallas  "));
    }

    // ──────────────────────────────── PIN ────────────────────────────────────

    [Fact]
    public void A_new_pin_has_four_digits_without_leading_zero()
    {
        for (var i = 0; i < 200; i++)
        {
            var pin = ChatRules.NewPin();
            Assert.True(ChatRules.IsPinShaped(pin));
            Assert.NotEqual('0', pin[0]);
        }
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("")]
    [InlineData(null)]
    public void A_malformed_pin_is_not_pin_shaped(string? pin)
    {
        Assert.False(ChatRules.IsPinShaped(pin));
    }

    /// <summary>El PIN se guarda con hash: el panel y el portal tienen que hablar el mismo formato.</summary>
    [Fact]
    public void The_pin_hash_verifies_only_the_issued_pin()
    {
        var access = new E.GuestPortalAccess { BookingId = Booking };
        var hash = GuestCareChatService.PinHasher.HashPassword(access, "4829");

        Assert.DoesNotContain("4829", hash);
        Assert.NotEqual(PasswordVerificationResult.Failed, GuestCareChatService.PinHasher.VerifyHashedPassword(access, hash, "4829"));
        Assert.Equal(PasswordVerificationResult.Failed, GuestCareChatService.PinHasher.VerifyHashedPassword(access, hash, "4828"));
    }

    /// <summary>
    /// Quien se fue sin pasar por recepción no conserva el acceso: el portal
    /// cierra a la hora de salida aunque la reserva siga en casa.
    /// </summary>
    [Fact]
    public void The_portal_closes_at_checkout_time_even_without_a_checkout()
    {
        Assert.True(ChatRules.PortalOpen(BookingStatus.CheckedIn, T0, T0.AddMinutes(-1)));
        Assert.False(ChatRules.PortalOpen(BookingStatus.CheckedIn, T0, T0));
    }

    [Fact]
    public void The_portal_closes_at_checkout()
    {
        Assert.False(ChatRules.PortalOpen(BookingStatus.CheckedOut, T0, T0.AddHours(-5)));
    }

    // ──────────────────────────────── indicadores ────────────────────────────

    [Fact]
    public void Response_time_pairs_each_guest_message_with_the_first_staff_reply()
    {
        var messages = new[]
        {
            Message(ChatAuthor.Guest, 0),
            Message(ChatAuthor.Guest, 1),
            Message(ChatAuthor.Staff, 4),
            Message(ChatAuthor.Guest, 10),
            Message(ChatAuthor.Staff, 12)
        };

        Assert.Equal(3, ChatRules.ResponseMinutes(messages));
    }

    /// <summary>Una nota interna no es una respuesta: el huésped sigue esperando.</summary>
    [Fact]
    public void An_internal_note_does_not_count_as_a_reply()
    {
        var messages = new[]
        {
            Message(ChatAuthor.Guest, 0),
            Message(ChatAuthor.Staff, 1, isInternal: true),
            Message(ChatAuthor.Staff, 6)
        };

        Assert.Equal(6, ChatRules.ResponseMinutes(messages));
    }

    [Fact]
    public void Response_time_does_not_mix_conversations()
    {
        var other = Guid.NewGuid();
        var messages = new[]
        {
            Message(ChatAuthor.Guest, 0),
            Message(ChatAuthor.Staff, 2, booking: other),
            Message(ChatAuthor.Staff, 10)
        };

        Assert.Equal(10, ChatRules.ResponseMinutes(messages));
    }

    [Fact]
    public void Response_time_is_zero_without_replies()
    {
        Assert.Equal(0, ChatRules.ResponseMinutes([Message(ChatAuthor.Guest, 0)]));
    }

    // ──────────────────────────────── archivado ──────────────────────────────

    [Fact]
    public void A_stay_still_in_house_is_never_archived()
    {
        Assert.False(ChatRules.ShouldArchive(BookingStatus.CheckedIn, T0, T0.AddDays(10), 24));
    }

    [Fact]
    public void A_checked_out_stay_waits_for_the_grace_period()
    {
        Assert.False(ChatRules.ShouldArchive(BookingStatus.CheckedOut, T0, T0.AddHours(23), 24));
        Assert.True(ChatRules.ShouldArchive(BookingStatus.CheckedOut, T0, T0.AddHours(24), 24));
    }

    /// <summary>La hora pactada de la reserva manda sobre la de la casa.</summary>
    [Fact]
    public void Checkout_uses_the_booking_time_before_the_property_time()
    {
        var day = new DateOnly(2026, 12, 3);
        var agreed = ChatRules.CheckoutUtc(day, new TimeOnly(15, 0), new TimeOnly(12, 0));
        var house = ChatRules.CheckoutUtc(day, null, new TimeOnly(12, 0));

        Assert.Equal(TimeSpan.FromHours(3), agreed - house);
        Assert.Equal(DateTimeKind.Utc, agreed.Kind);
    }

    /// <summary>El histórico conserva todo, notas internas incluidas, en orden y en UTC.</summary>
    [Fact]
    public void The_archived_transcript_round_trips()
    {
        var messages = new[]
        {
            Message(ChatAuthor.Staff, 5, body: "En camino"),
            Message(ChatAuthor.Guest, 0, body: "¿Me traen hielo? «gracias»"),
            Message(ChatAuthor.Staff, 6, isInternal: true, body: "Revisar minibar")
        };

        var compressed = ChatRules.Compress(messages);
        var restored = ChatRules.Decompress(compressed, Property, Booking);

        Assert.Equal(3, restored.Count);
        Assert.Equal(messages.OrderBy(m => m.SentAtUtc).Select(m => m.Id), restored.Select(m => m.Id));
        Assert.Equal("¿Me traen hielo? «gracias»", restored[0].Body);
        Assert.True(restored[2].IsInternal);
        Assert.Equal(ChatAuthor.Staff, restored[1].Author);
        Assert.All(restored, m => Assert.Equal(DateTimeKind.Utc, m.SentAtUtc.Kind));
        Assert.Equal(T0, restored[0].SentAtUtc);
    }

    // ──────────────────────────────── avisos en vivo ─────────────────────────

    private static ChatEvent Event(Guid booking, bool isInternal = false) =>
        new(Property, booking, Guid.NewGuid(), ChatAuthor.Staff, isInternal);

    /// <summary>El filtro del portal: su estancia y sin notas internas.</summary>
    [Fact]
    public async Task A_subscriber_only_receives_events_that_pass_its_filter()
    {
        var broadcaster = new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance);
        var received = new List<ChatEvent>();
        using var _ = broadcaster.Subscribe(e => e.BookingId == Booking && !e.IsInternal, e => { received.Add(e); return Task.CompletedTask; });

        await broadcaster.PublishAsync(Event(Booking));
        await broadcaster.PublishAsync(Event(Booking, isInternal: true));
        await broadcaster.PublishAsync(Event(Guid.NewGuid()));

        var only = Assert.Single(received);
        Assert.False(only.IsInternal);
    }

    [Fact]
    public async Task A_disposed_subscription_stops_receiving()
    {
        var broadcaster = new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance);
        var count = 0;
        var subscription = broadcaster.Subscribe(_ => true, _ => { count++; return Task.CompletedTask; });

        await broadcaster.PublishAsync(Event(Booking));
        subscription.Dispose();
        await broadcaster.PublishAsync(Event(Booking));

        Assert.Equal(1, count);
        Assert.Equal(0, broadcaster.Count);
    }

    /// <summary>Una pantalla que falla no puede dejar sin aviso a las demás.</summary>
    [Fact]
    public async Task A_failing_subscriber_does_not_block_the_others()
    {
        var broadcaster = new InMemoryChatBroadcaster(NullLogger<InMemoryChatBroadcaster>.Instance);
        var delivered = false;
        using var bad = broadcaster.Subscribe(_ => true, _ => throw new InvalidOperationException("pantalla cerrada"));
        using var good = broadcaster.Subscribe(_ => true, _ => { delivered = true; return Task.CompletedTask; });

        await broadcaster.PublishAsync(Event(Booking));

        Assert.True(delivered);
    }

    // ──────────────────────────────── pedidos sobre estancias reales ─────────

    /// <summary>
    /// Con estancias reales, el mock solo pone pedidos: ni huéspedes inventados
    /// ni mensajes de chat de ejemplo.
    /// </summary>
    [Fact]
    public async Task The_mock_on_real_stays_adds_orders_but_no_sample_chat()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var stay = new InHouseStay(Guid.NewGuid(), "Cabaña 1", "Huésped real", "BK-1", today, today.AddDays(2),
            DateTimeOffset.Now.AddDays(2), Pin: "");
        var mock = new GuestCareMockService(new MenuMockService(), new BookingMockService());

        await mock.InitializeAsync([stay]);
        var snapshot = await mock.GetSnapshotAsync();

        var conversation = Assert.Single(snapshot.Conversations);
        Assert.Equal(stay.Id, conversation.Stay.Id);
        Assert.DoesNotContain(conversation.Messages, m => m.Kind is CareMessageKind.Guest or CareMessageKind.Staff);
        Assert.All(snapshot.Orders, o => Assert.Equal(stay.Id, o.StayId));
        Assert.NotEmpty(snapshot.Orders);
    }

    /// <summary>
    /// El PIN caduca a la hora de salida, pero el huésped sigue en casa hasta
    /// el check-out: puede pedir hielo por teléfono aunque ya no entre al portal.
    /// </summary>
    [Fact]
    public async Task An_overdue_stay_can_still_order_by_phone()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var overdue = new InHouseStay(Guid.NewGuid(), "Cabaña 1", "Huésped real", "BK-1", today.AddDays(-3), today.AddDays(-1),
            DateTimeOffset.Now.AddDays(-1), Pin: "");
        var mock = new GuestCareMockService(new MenuMockService(), new BookingMockService());
        await mock.InitializeAsync([overdue]);
        var catalog = (await mock.GetSnapshotAsync()).Catalog;

        Assert.False(overdue.HasAccess(DateTimeOffset.Now));
        var order = await mock.CreateOrderAsync(new CareOrderDraft
        {
            StayId = overdue.Id,
            Channel = CareChannel.Phone,
            Billing = CareBilling.Free,
            Quantities = new() { [catalog.First(x => x.Name == "Hielo").Key] = 1 }
        });

        Assert.Equal(overdue.Id, order.StayId);
    }

    [Fact]
    public async Task The_mock_with_no_real_stays_has_no_orders()
    {
        var mock = new GuestCareMockService(new MenuMockService(), new BookingMockService());

        await mock.InitializeAsync([]);

        Assert.Empty((await mock.GetSnapshotAsync()).Orders);
    }
}
