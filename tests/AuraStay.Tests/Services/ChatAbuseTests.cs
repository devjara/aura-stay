using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// El filtro de basura y los frenos del chat. La regla de oro: ante la duda,
/// pasa. Más vale colar un mensaje tonto que rechazar una petición real.
/// </summary>
public sealed class ChatAbuseTests
{
    private static ChatVerdict Guest(string? text, params string[] recent) => ChatContentFilter.Inspect(text, ChatAuthor.Guest, recent);

    // ──────────────────────────────── peticiones reales ──────────────────────

    [Theory]
    [InlineData("¿Me pueden traer dos toallas extra?")]
    [InlineData("La regadera no tiene agua caliente")]
    [InlineData("Necesito hielo y 2 cocas en la Cabaña Marea, por favor")]
    [InlineData("Gracias!!")]
    [InlineData("ok")]
    [InlineData("👍")]
    [InlineData("A qué hora es el check-out?")]
    [InlineData("WiFi no funciona")]
    [InlineData("Construcción ruidosa en la habitación de al lado desde las 7")]
    [InlineData("Can we get late checkout tomorrow? Strengths of the AC are low")]
    [InlineData("Mi vuelo sale a las 15:00, ¿pueden pedirme un taxi a las 12:30?")]
    [InlineData("La ubicación es https://maps.app.goo.gl/abc123 ahí los espero")]
    [InlineData("Holaaaaaa buenas noches")]
    [InlineData("Habitación 1000000 jaja no, la 12")]
    public void A_real_request_passes(string text)
    {
        var verdict = Guest(text);
        Assert.True(verdict.Accepted, $"«{text}» se rechazó: {verdict.Rejection}");
    }

    // ──────────────────────────────── basura ─────────────────────────────────

    [Theory]
    [InlineData("   ", ChatRejection.Empty)]
    [InlineData("​​​", ChatRejection.Empty)]
    [InlineData(null, ChatRejection.Empty)]
    [InlineData("....", ChatRejection.NoContent)]
    [InlineData("???!!!", ChatRejection.NoContent)]
    [InlineData("asdfghjkl", ChatRejection.Gibberish)]
    [InlineData("sdkjfhskdjfh sdkjfhsdkf", ChatRejection.Gibberish)]
    [InlineData("qwerty qwerty", ChatRejection.Gibberish)]
    [InlineData("jajajajajajajaja", ChatRejection.Repetitive)]
    [InlineData("hola hola hola hola", ChatRejection.Repetitive)]
    [InlineData("gana dinero www.spam.example y https://otro.example", ChatRejection.TooManyLinks)]
    public void Junk_is_rejected(string? text, ChatRejection expected)
    {
        Assert.Equal(expected, Guest(text).Rejection);
    }

    [Fact]
    public void An_overlong_message_is_rejected_not_truncated()
    {
        Assert.Equal(ChatRejection.TooLong, Guest(new string('a', ChatRules.MaxBody + 1)).Rejection);
    }

    /// <summary>Una palabra rara en una frase normal no basta para tirarla.</summary>
    [Fact]
    public void One_odd_word_in_a_sentence_does_not_make_it_junk()
    {
        Assert.True(Guest("Por favor revisen el aire, hace un ruido raro tipo brrrrrzzz desde anoche").Accepted);
    }

    /// <summary>Una ristra de emojis no se rechaza: se recorta a tres y ya no estorba.</summary>
    [Fact]
    public void An_emoji_flood_is_trimmed_to_three()
    {
        var verdict = Guest("😀😀😀😀😀😀😀😀😀😀😀😀😀");
        Assert.True(verdict.Accepted);
        Assert.Equal("😀😀😀", verdict.Body);
    }

    [Fact]
    public void Runs_of_the_same_character_are_trimmed_except_digits()
    {
        Assert.Equal("Holaaa!!!", ChatContentFilter.CollapseRuns("Holaaaaaaaa!!!!!!!"));
        Assert.Equal("1000000", ChatContentFilter.CollapseRuns("1000000"));
    }

    // ──────────────────────────────── repetidos ──────────────────────────────

    /// <summary>El mismo texto, con otras mayúsculas, tildes o signos, es el mismo mensaje.</summary>
    [Fact]
    public void A_repeated_message_is_rejected_as_duplicate()
    {
        var verdict = Guest("¿Me traen toallas?", "me traen toallas");
        Assert.Equal(ChatRejection.Duplicate, verdict.Rejection);
        Assert.False(verdict.IsJunk);
    }

    /// <summary>Las respuestas rápidas del personal se repiten a propósito.</summary>
    [Fact]
    public void Staff_messages_are_only_checked_for_content()
    {
        Assert.True(ChatContentFilter.Inspect("En camino a tu unidad", ChatAuthor.Staff, ["En camino a tu unidad"]).Accepted);
        Assert.Equal(ChatRejection.NoContent, ChatContentFilter.Inspect("...", ChatAuthor.Staff).Rejection);
    }

    [Fact]
    public void Junk_counts_as_a_strike_but_empty_does_not()
    {
        Assert.True(Guest("asdfghjkl").IsJunk);
        Assert.False(Guest("  ").IsJunk);
    }

    // ──────────────────────────────── frenos ─────────────────────────────────

    private static (ChatThrottle Throttle, FakeTimeProvider Clock) Throttle()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero));
        return (new ChatThrottle(clock), clock);
    }

    [Fact]
    public void Three_junk_messages_pause_the_stay()
    {
        var (throttle, _) = Throttle();
        var booking = Guid.NewGuid();

        Assert.Null(throttle.Strike(booking));
        Assert.Null(throttle.Strike(booking));
        Assert.NotNull(throttle.Strike(booking));
        Assert.NotNull(throttle.PausedUntil(booking));
        Assert.Null(throttle.PausedUntil(Guid.NewGuid()));
    }

    [Fact]
    public void The_pause_ends_after_the_cooldown()
    {
        var (throttle, clock) = Throttle();
        var booking = Guid.NewGuid();
        for (var i = 0; i < ChatThrottle.MaxStrikes; i++) throttle.Strike(booking);

        clock.Advance(ChatThrottle.Cooldown);

        Assert.Null(throttle.PausedUntil(booking));
    }

    /// <summary>Basura espaciada en el tiempo no suma: la ventana desliza.</summary>
    [Fact]
    public void Old_strikes_expire()
    {
        var (throttle, clock) = Throttle();
        var booking = Guid.NewGuid();

        throttle.Strike(booking);
        throttle.Strike(booking);
        clock.Advance(ChatThrottle.StrikeWindow);

        Assert.Null(throttle.Strike(booking));
    }

    [Fact]
    public void A_client_gets_a_limited_number_of_pin_attempts()
    {
        var (throttle, clock) = Throttle();

        for (var i = 0; i < ChatThrottle.MaxPinAttemptsPerClient; i++)
            Assert.True(throttle.TryPinAttempt("10.0.0.7"));

        Assert.False(throttle.TryPinAttempt("10.0.0.7"));
        Assert.True(throttle.TryPinAttempt("10.0.0.8"));

        clock.Advance(ChatThrottle.PinWindow);
        Assert.True(throttle.TryPinAttempt("10.0.0.7"));
    }

    /// <summary>Sin IP conocida no se limita: un cubo compartido castigaría a todos.</summary>
    [Fact]
    public void An_unknown_client_is_not_limited()
    {
        var (throttle, _) = Throttle();
        for (var i = 0; i < ChatThrottle.MaxPinAttemptsPerClient * 2; i++)
            Assert.True(throttle.TryPinAttempt(null));
    }

    /// <summary>Dos envíos de la misma estancia no corren a la vez: el segundo espera.</summary>
    [Fact]
    public async Task Sends_of_one_stay_take_turns()
    {
        var (throttle, _) = Throttle();
        var booking = Guid.NewGuid();

        var first = await throttle.EnterAsync(booking);
        var second = throttle.EnterAsync(booking);
        await Task.Delay(50);
        Assert.False(second.IsCompleted);

        first.Dispose();
        (await second.WaitAsync(TimeSpan.FromSeconds(2))).Dispose();
    }
}
