using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using AuraStay.Web.Features.Notifications.History.Models;
using AuraStay.Web.Features.Notifications.History.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Notifications;

/// <summary>El historial de correos y el cambio de idioma de una reserva, contra SQL Server.</summary>
[Collection(SqlCollection.Name)]
public sealed class EmailHistorySqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateTime Now = new(2032, 5, 20, 18, 0, 0, DateTimeKind.Utc);
    private readonly string _run = $"{Guid.NewGuid():N}"[..8];
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(Now));

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using (var db = database.CreateContext())
            await db.EmailMessages.IgnoreQueryFilters().Where(m => m.ToAddress.Contains(_run)).ExecuteDeleteAsync();
        await TestStays.RetireAsync(database);
    }

    /// <summary>Lo que se preparó sin el envío activado no aparece como enviado.</summary>
    [Fact]
    public async Task What_never_left_is_not_shown_as_sent()
    {
        await MailAsync(EmailStatus.Sent, provider: $"{LogEmailTransport.IdPrefix}{Guid.NewGuid():N}");
        await MailAsync(EmailStatus.Sent, provider: $"{Guid.NewGuid()}");
        await MailAsync(EmailStatus.Bounced);
        await MailAsync(EmailStatus.Failed, error: "The domain is not verified");
        await MailAsync(EmailStatus.Queued);

        var page = await PageAsync(new());

        Assert.Equal(5, page.Total);
        Assert.Equal((1, 1, 2, 1), (page.Counts[EmailOutcome.NotSent], page.Counts[EmailOutcome.Sent], page.Counts[EmailOutcome.Problem], page.Counts[EmailOutcome.Waiting]));
        Assert.DoesNotContain(page.Slice.Items, r => r.Detail?.Contains("domain") == true);
    }

    /// <summary>Lo que quedó en el buzón de pruebas tiene su propio estado: ni enviado ni perdido.</summary>
    [Fact]
    public async Task Mail_in_the_test_inbox_has_its_own_state()
    {
        await MailAsync(EmailStatus.Sent, provider: $"{TestInboxTransport.IdPrefix}{Guid.NewGuid():N}");
        await MailAsync(EmailStatus.Sent, provider: $"{Guid.NewGuid()}");

        var page = await PageAsync(new() { Outcome = EmailOutcome.TestInbox });

        Assert.Equal((1, 1), (page.Counts[EmailOutcome.TestInbox], page.Counts[EmailOutcome.Sent]));
        Assert.Equal("Buzón de pruebas", Assert.Single(page.Slice.Items).Status);
    }

    /// <summary>Cada resultado filtra justo los correos que cuenta.</summary>
    [Fact]
    public async Task Every_filter_returns_what_it_counts()
    {
        foreach (var status in Enum.GetValues<EmailStatus>())
            await MailAsync(status, provider: $"{Guid.NewGuid()}");
        await MailAsync(EmailStatus.Sent, provider: $"{LogEmailTransport.IdPrefix}{Guid.NewGuid():N}");
        await MailAsync(EmailStatus.Sent, provider: $"{TestInboxTransport.IdPrefix}{Guid.NewGuid():N}");

        foreach (var outcome in Enum.GetValues<EmailOutcome>())
        {
            var page = await PageAsync(new() { Outcome = outcome });
            Assert.Equal(page.Counts[outcome], page.Slice.Items.Count);
            Assert.All(page.Slice.Items, r => Assert.Equal(outcome, r.Outcome));
        }
    }

    /// <summary>Se busca por folio, se separa huésped de equipo y el periodo recorta lo antiguo.</summary>
    [Fact]
    public async Task Search_audience_and_period_narrow_the_list()
    {
        var stay = await TestStays.CheckedInAsync(database);
        await MailAsync(EmailStatus.Delivered, related: stay.Id);
        await MailAsync(EmailStatus.Delivered, kind: EmailTemplates.PasswordResetKind);
        await MailAsync(EmailStatus.Delivered, at: Now.AddDays(-45));

        Assert.Equal(2, (await PageAsync(new())).Total);
        Assert.Equal(3, (await PageAsync(new() { Days = 0 })).Total);
        Assert.Equal("Cambio de contraseña", Assert.Single((await PageAsync(new() { Audience = EmailAudience.Staff })).Slice.Items).KindLabel);
        Assert.Equal(stay.BookingCode, Assert.Single((await History().GetAsync(new() { Search = stay.BookingCode })).Slice.Items).BookingCode);
    }

    /// <summary>Lo más reciente va primero y una página que ya no existe cae en la última.</summary>
    [Fact]
    public async Task Pages_are_sorted_and_stay_in_range()
    {
        for (var i = 0; i < EmailHistoryService.PageSize + 2; i++)
            await MailAsync(EmailStatus.Delivered, at: Now.AddMinutes(-i));

        var first = await PageAsync(new());
        var last = await PageAsync(new(), page: 9);

        Assert.Equal(EmailHistoryService.PageSize, first.Slice.Items.Count);
        Assert.True(first.Slice.Items[0].CreatedAt > first.Slice.Items[^1].CreatedAt);
        Assert.Equal((2, 2), (last.Slice.Page, last.Slice.Items.Count));
    }

    /// <summary>Una propiedad no ve los correos de otra.</summary>
    [Fact]
    public async Task Another_property_sees_nothing()
    {
        await MailAsync(EmailStatus.Delivered);

        Assert.Equal(0, (await History(Guid.NewGuid()).GetAsync(new() { Days = 0 })).Total);
    }

    /// <summary>El idioma de una reserva ya creada se cambia y se puede devolver al del alojamiento.</summary>
    [Fact]
    public async Task The_language_of_a_booking_can_change()
    {
        var stay = await TestStays.CheckedInAsync(database, BookingStatus.Confirmed);

        Assert.Equal("de", (await Bookings(TestGuard.Allow).ChangeLanguageAsync(stay.Id, "de"))!.GuestLanguage);
        Assert.Null((await Bookings(TestGuard.Allow).ChangeLanguageAsync(stay.Id, null))!.GuestLanguage);
        Assert.Null(await Bookings(TestGuard.Allow).ChangeLanguageAsync(Guid.NewGuid(), "de"));
    }

    /// <summary>No se guarda un idioma desconocido, ni sin permiso, ni en una reserva cancelada.</summary>
    [Fact]
    public async Task Invalid_language_changes_are_rejected()
    {
        var stay = await TestStays.CheckedInAsync(database, BookingStatus.Confirmed);
        var cancelled = await TestStays.CheckedInAsync(database, BookingStatus.Cancelled);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Bookings(TestGuard.Allow).ChangeLanguageAsync(stay.Id, "it"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bookings(TestGuard.Allow).ChangeLanguageAsync(cancelled.Id, "en"));
        await Assert.ThrowsAnyAsync<Exception>(() => Bookings(TestGuard.Deny).ChangeLanguageAsync(stay.Id, "en"));
    }

    private Task<EmailHistoryPage> PageAsync(EmailHistoryFilter filter, int page = 1) => History().GetAsync(filter with { Search = _run }, page);

    private EmailHistoryService History(Guid? property = null) => new(new SqlContextFactory(database), new Tenant(property ?? SeedIds.Property), _time);

    private BookingService Bookings(TestGuard guard) => new(new SqlContextFactory(database), new Tenant(SeedIds.Property),
        TestSession.For(null), guard, NullLogger<BookingService>.Instance);

    private async Task MailAsync(EmailStatus status, string kind = GuestEmailKinds.Confirmed, string? provider = null, string? error = null,
        Guid? related = null, DateTime? at = null)
    {
        await using var db = database.CreateContext();
        db.EmailMessages.Add(new E.EmailMessage
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Kind = kind,
            ToAddress = $"ana@{_run}.test",
            FromAddress = "hotel@correo.test",
            Subject = "Tu reserva",
            HtmlBody = "x",
            TextBody = "x",
            Status = status,
            ProviderMessageId = provider,
            LastError = error,
            RelatedEntityId = related,
            NextAttemptAtUtc = new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            CreatedAtUtc = at ?? Now.AddMinutes(-1)
        });
        await db.SaveChangesAsync();
    }

    private sealed class Tenant(Guid property) : ITenantContext
    {
        public Guid? PropertyId => property;
        public bool IsSuperAdmin => false;
    }
}
