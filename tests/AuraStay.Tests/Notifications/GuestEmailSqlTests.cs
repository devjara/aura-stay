using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Notifications;

/// <summary>
/// Cuándo sale cada correo al huésped, contra SQL Server. El reloj está en 2031 para que las reservas sembradas no participen.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class GuestEmailSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-6), "test", "test");
    private static readonly DateOnly Today = new(2031, 3, 10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2031, 3, 10, 18, 0, 0, TimeSpan.Zero));
    private readonly List<Guid> _bookings = [];

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async Task InitializeAsync()
    {
        _time.SetLocalTimeZone(Zone);
        await CleanAsync();
        await using var db = database.CreateContext();
        await GuestEmailStore.RulesAsync(db, SeedIds.Property, Now.AddDays(-30));
    }

    public Task DisposeAsync() => CleanAsync();

    private async Task CleanAsync()
    {
        await using var db = database.CreateContext();
        await db.EmailMessages.Where(m => m.Kind.StartsWith("guest.")).ExecuteDeleteAsync();
        await db.GuestEmailRules.ExecuteDeleteAsync();
        await db.NotificationTemplates.Where(t => t.EventType.StartsWith("guest.")).ExecuteDeleteAsync();
        await db.Payments.Where(p => p.BookingId != null && _bookings.Contains(p.BookingId.Value)).ExecuteDeleteAsync();
        await db.BookingStatusHistory.Where(h => _bookings.Contains(h.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
        await db.Guests.Where(g => g.Email.EndsWith("@guest-mail.test")).ExecuteDeleteAsync();
    }

    /// <summary>La confirmación sale una vez, en el idioma de la reserva, aunque pasen dos vueltas a la vez.</summary>
    [Fact]
    public async Task A_confirmed_booking_is_announced_once_in_its_language()
    {
        var id = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddMinutes(-1), "fr");

        await Task.WhenAll(Sender().RunAsync(SeedIds.Property), Sender().RunAsync(SeedIds.Property));
        await Sender().RunAsync(SeedIds.Property);

        var mail = Assert.Single(await MailsAsync(id));
        Assert.Equal(GuestEmailKinds.Confirmed, mail.Kind);
        Assert.StartsWith("Votre réservation", mail.Subject);
    }

    /// <summary>Sin idioma en la reserva, manda el del alojamiento.</summary>
    [Fact]
    public async Task Without_a_language_the_property_decides()
    {
        var id = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddMinutes(-1), null);

        await Sender().RunAsync(SeedIds.Property);

        Assert.StartsWith("Tu reserva", Assert.Single(await MailsAsync(id)).Subject);
    }

    /// <summary>Una reserva sin confirmar, o confirmada hace días, no avisa.</summary>
    [Fact]
    public async Task Pending_and_old_bookings_stay_quiet()
    {
        var pending = await BookingAsync(BookingStatus.Pending, Today.AddDays(20), Now.AddMinutes(-1), null);
        var old = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddDays(-5), null);

        await Sender().RunAsync(SeedIds.Property);

        Assert.Empty(await MailsAsync(pending));
        Assert.Empty(await MailsAsync(old));
    }

    /// <summary>Un registro con fecha futura, como los de los datos de ejemplo, no avisa antes de su hora.</summary>
    [Fact]
    public async Task Nothing_dated_in_the_future_is_announced()
    {
        var id = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddDays(6), null);
        await PaymentAsync(id, 900m, PaymentType.Deposit, Now.AddDays(6));

        await Sender().RunAsync(SeedIds.Property);

        Assert.Empty(await MailsAsync(id));
    }

    /// <summary>Encender un correo no avisa de lo que ya había pasado.</summary>
    [Fact]
    public async Task Turning_an_email_on_does_not_look_back()
    {
        var service = Settings(TestGuard.Allow);
        var draft = (await service.GetAsync()).Saved.Copy();
        draft.Enabled[GuestEmailKinds.Confirmed] = false;
        await service.SaveAsync(draft);

        var before = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddMinutes(-1), null);
        await Sender().RunAsync(SeedIds.Property);
        draft.Enabled[GuestEmailKinds.Confirmed] = true;
        await service.SaveAsync(draft);
        _time.Advance(TimeSpan.FromMinutes(5));
        var after = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(30), Now.AddMinutes(-1), null);
        await Sender().RunAsync(SeedIds.Property);

        Assert.Empty(await MailsAsync(before));
        Assert.Single(await MailsAsync(after));
    }

    /// <summary>Cada cobro avisa por su lado; un reembolso no.</summary>
    [Fact]
    public async Task Each_payment_is_announced_and_refunds_are_not()
    {
        var id = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddDays(-5), null);
        await PaymentAsync(id, 1000m, PaymentType.Deposit, Now);
        await PaymentAsync(id, 500m, PaymentType.Balance, Now);
        await PaymentAsync(id, 200m, PaymentType.Refund, Now);
        await PaymentAsync(id, 700m, PaymentType.Balance, Now.AddDays(-4));

        await Sender().RunAsync(SeedIds.Property);
        await Sender().RunAsync(SeedIds.Property);

        var mails = await MailsAsync(id);
        Assert.Equal(2, mails.Count);
        Assert.All(mails, m => Assert.Equal(GuestEmailKinds.Payment, m.Kind));
        Assert.Contains(mails, m => m.TextBody.Contains("1,000.00"));
        Assert.Contains(mails, m => m.TextBody.Contains("500.00"));
    }

    /// <summary>El correo de llegada sale el día que toca, de día, y no a quien reservó con menos antelación.</summary>
    [Fact]
    public async Task The_arrival_email_goes_out_on_its_day()
    {
        var near = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(3), Now.AddDays(-10), null);
        var far = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(4), Now.AddDays(-10), null);
        var late = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(2), Now.AddDays(-1).AddHours(12), null);
        var cancelled = await BookingAsync(BookingStatus.Cancelled, Today.AddDays(3), Now.AddDays(-10), null);

        _time.SetUtcNow(new DateTimeOffset(2031, 3, 11, 4, 0, 0, TimeSpan.Zero));
        await Sender().RunAsync(SeedIds.Property);
        Assert.Empty((await MailsAsync(near)).Where(m => m.Kind == GuestEmailKinds.Arrival));

        _time.SetUtcNow(new DateTimeOffset(2031, 3, 11, 16, 0, 0, TimeSpan.Zero));
        await Sender().RunAsync(SeedIds.Property);
        await Sender().RunAsync(SeedIds.Property);

        Assert.Contains("Faltan 2 días", Assert.Single(await MailsAsync(near)).HtmlBody);
        Assert.Single(await MailsAsync(far));
        Assert.DoesNotContain(await MailsAsync(late), m => m.Kind == GuestEmailKinds.Arrival);
        Assert.Empty(await MailsAsync(cancelled));
    }

    /// <summary>La cancelación avisa mientras la estancia no haya pasado.</summary>
    [Fact]
    public async Task A_cancellation_is_announced()
    {
        var id = await BookingAsync(BookingStatus.Cancelled, Today.AddDays(5), Now.AddMinutes(-1), "en");
        var past = await BookingAsync(BookingStatus.Cancelled, Today.AddDays(-9), Now.AddMinutes(-1), "en");

        await Sender().RunAsync(SeedIds.Property);

        Assert.EndsWith("has been cancelled", Assert.Single(await MailsAsync(id)).Subject);
        Assert.Empty(await MailsAsync(past));
    }

    /// <summary>El agradecimiento sale al día siguiente de la salida, y solo si se encendió.</summary>
    [Fact]
    public async Task Thanks_go_out_the_day_after_when_enabled()
    {
        var id = await BookingAsync(BookingStatus.CheckedOut, Today.AddDays(-3), Now.AddHours(-1), null);
        await using (var db = database.CreateContext())
            await db.GuestEmailRules.Where(r => r.Kind == GuestEmailKinds.Thanks).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsEnabled, true));

        await Sender().RunAsync(SeedIds.Property);
        Assert.Empty(await MailsAsync(id));

        _time.Advance(TimeSpan.FromDays(1));
        await Sender().RunAsync(SeedIds.Property);
        Assert.Equal(GuestEmailKinds.Thanks, Assert.Single(await MailsAsync(id)).Kind);
    }

    /// <summary>El acuse de un evento nace apagado y, encendido, sale una vez por solicitud nueva.</summary>
    [Fact]
    public async Task An_event_request_is_acknowledged_once_when_enabled()
    {
        var id = Guid.CreateVersion7();
        await using var db = database.CreateContext();
        db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
        {
            Id = id, PropertyId = SeedIds.Property, EventType = PrivateEventType.Other, CustomTypeName = "Bautizo", Title = "Bautizo de Leo", DesiredDate = Today.AddDays(40),
            EstimatedGuests = 30, ClientName = "Marta Salas", ClientEmail = "marta@guest-mail.test", Status = InquiryStatus.New, CreatedAtUtc = Now.AddMinutes(-1)
        });
        await db.SaveChangesAsync();

        try
        {
            await Sender().RunAsync(SeedIds.Property);
            Assert.Empty(await MailsAsync(id));

            await db.GuestEmailRules.Where(r => r.Kind == GuestEmailKinds.Event).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsEnabled, true));
            await Task.WhenAll(Sender().RunAsync(SeedIds.Property), Sender().RunAsync(SeedIds.Property));
            await Sender().RunAsync(SeedIds.Property);

            var mail = Assert.Single(await MailsAsync(id));
            Assert.Equal((GuestEmailKinds.Event, "marta@guest-mail.test"), (mail.Kind, mail.ToAddress));
            Assert.Contains("Bautizo", mail.TextBody);
        }
        finally
        {
            await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id).ExecuteDeleteAsync();
        }
    }

    /// <summary>El mensaje propio se guarda por idioma, viaja en el correo de ese idioma y se borra al vaciarlo.</summary>
    [Fact]
    public async Task Own_messages_are_saved_per_language()
    {
        var service = Settings(TestGuard.Allow);
        var draft = (await service.GetAsync()).Saved.Copy();
        draft.SetMessage(GuestEmailKinds.Confirmed, "de", "Der Parkplatz ist neben dem Eingang.");
        draft.DaysBefore = 7;
        await service.SaveAsync(draft);
        Assert.True((await service.GetAsync()).Saved.SameAs(draft));

        var german = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(20), Now.AddMinutes(-1), "de");
        var spanish = await BookingAsync(BookingStatus.Confirmed, Today.AddDays(40), Now.AddMinutes(-1), "es");
        await Sender().RunAsync(SeedIds.Property);
        Assert.Contains("Parkplatz", Assert.Single(await MailsAsync(german)).HtmlBody);
        Assert.DoesNotContain("Parkplatz", Assert.Single(await MailsAsync(spanish)).HtmlBody);

        draft.SetMessage(GuestEmailKinds.Confirmed, "de", "");
        await service.SaveAsync(draft);
        Assert.Empty((await service.GetAsync()).Saved.Messages);
    }

    /// <summary>Sin permiso de editar no se guarda ni se manda la prueba.</summary>
    [Fact]
    public async Task Saving_and_testing_need_the_permission()
    {
        var service = Settings(TestGuard.Deny);

        await Assert.ThrowsAnyAsync<Exception>(() => service.SaveAsync(new GuestEmailDraft()));
        await Assert.ThrowsAnyAsync<Exception>(() => service.SendTestAsync(GuestEmailKinds.Confirmed, "es", new GuestEmailDraft()));
    }

    /// <summary>La prueba va solo a quien la pide y se puede repetir.</summary>
    [Fact]
    public async Task The_test_email_goes_to_whoever_asks()
    {
        await using var db = database.CreateContext();
        var user = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.PropertyId == SeedIds.Property && u.IsActive && u.Email != null && u.Email != "" && u.Id != SystemIds.SystemUser);
        var service = Settings(TestGuard.Allow, user.Id);

        await service.SendTestAsync(GuestEmailKinds.Payment, "en", new GuestEmailDraft());
        await service.SendTestAsync(GuestEmailKinds.Payment, "en", new GuestEmailDraft());

        var mails = await db.EmailMessages.Where(m => m.Kind == GuestEmailKinds.Test).ToListAsync();
        Assert.Equal(2, mails.Count);
        Assert.All(mails, m => Assert.Equal(user.Email!.ToLowerInvariant(), m.ToAddress));
    }

    private async Task<Guid> BookingAsync(BookingStatus status, DateOnly checkIn, DateTime changedAt, string? language)
    {
        await using var db = database.CreateContext();
        var unit = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property).OrderBy(u => u.Name).FirstAsync();
        var id = Guid.CreateVersion7();
        var guest = new E.Guest { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, FirstName = "Ana", LastName = "—", Email = $"{id:N}@guest-mail.test", CreatedAtUtc = changedAt };

        db.Guests.Add(guest);
        db.Bookings.Add(new E.Booking
        {
            Id = id,
            PropertyId = SeedIds.Property,
            UnitId = unit.Id,
            GuestId = guest.Id,
            BookingCode = $"TST-{id:N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(2),
            Adults = 2,
            Status = status,
            Currency = "MXN",
            LanguageCode = language,
            SubtotalAmount = 4000m,
            TotalAmount = 4000m,
            PaidAmount = 1500m,
            CreatedAtUtc = changedAt,
            UpdatedAtUtc = changedAt
        });
        db.BookingStatusHistory.Add(new E.BookingStatusHistory { Id = Guid.CreateVersion7(), BookingId = id, ToStatus = status, ChangedAtUtc = changedAt });
        _bookings.Add(id);
        await db.SaveChangesAsync();
        return id;
    }

    private async Task PaymentAsync(Guid booking, decimal amount, PaymentType type, DateTime at)
    {
        await using var db = database.CreateContext();
        db.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(new DateTimeOffset(at)),
            PropertyId = SeedIds.Property,
            BookingId = booking,
            Provider = PaymentProvider.Transfer,
            PaymentType = type,
            Amount = amount,
            Currency = "MXN",
            Status = PaymentStatus.Succeeded,
            PaidAtUtc = at.Date
        });
        await db.SaveChangesAsync();
    }

    private async Task<List<E.EmailMessage>> MailsAsync(Guid booking)
    {
        await using var db = database.CreateContext();
        return await db.EmailMessages.AsNoTracking().Where(m => m.RelatedEntityId == booking).ToListAsync();
    }

    private EmailOutbox Outbox() => new(new SqlContextFactory(database),
        Options.Create(new EmailOptions { PublicBaseUrl = "https://panel.test", PlatformDomain = "correo.test" }), _time, NullLogger<EmailOutbox>.Instance);

    private GuestEmailSender Sender() => new(new SqlContextFactory(database), Outbox(), _time, NullLogger<GuestEmailSender>.Instance);

    private GuestEmailSettingsService Settings(TestGuard guard, Guid? user = null) => new(new SqlContextFactory(database), new Tenant(),
        TestSession.For(user), guard, Outbox(), new LogEmailTransport(Options.Create(new EmailOptions()), NullLogger<LogEmailTransport>.Instance),
        _time, NullLogger<GuestEmailSettingsService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
