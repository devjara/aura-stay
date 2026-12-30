using System.Net;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Automation;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Notifications;

/// <summary>Los huecos y la clave, sin base de datos.</summary>
public sealed class AutomationRulesTests
{
    private static DateOnly Day(int day) => new(2031, 3, day);

    /// <summary>Las estancias encimadas o que empezaron antes no inventan noches libres.</summary>
    [Fact]
    public void Gaps_survive_overlaps_and_edges()
    {
        var gaps = AutomationReader.Gaps(Day(10), Day(20), [(Day(8), Day(11)), (Day(13), Day(16)), (Day(14), Day(15)), (Day(19), Day(25))]);

        Assert.Equal([(Day(11), Day(13)), (Day(16), Day(19))], gaps);
    }

    /// <summary>Sin nada vendido, todo es un hueco; lleno, ninguno.</summary>
    [Fact]
    public void Gaps_of_an_empty_and_a_full_unit()
    {
        Assert.Equal([(Day(10), Day(12))], AutomationReader.Gaps(Day(10), Day(12), []));
        Assert.Empty(AutomationReader.Gaps(Day(10), Day(12), [(Day(1), Day(30))]));
    }

    /// <summary>Una clave corta deja la conexión apagada aunque coincida.</summary>
    [Theory]
    [InlineData("", "", false)]
    [InlineData("corta", "corta", false)]
    [InlineData("0123456789012345678901234567890123", "0123456789012345678901234567890123", true)]
    [InlineData("0123456789012345678901234567890123", "0123456789012345678901234567890124", false)]
    [InlineData("0123456789012345678901234567890123", null, false)]
    public void Only_a_long_and_equal_key_opens(string configured, string? sent, bool expected) =>
        Assert.Equal(expected, new AutomationOptions { ApiKey = configured }.Accepts(sent));
}

/// <summary>
/// Los eventos de reservas y cobros y las consultas de n8n, contra SQL Server. El reloj está en 2032 para que las reservas sembradas no participen.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class AutomationSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string Key = "clave-de-prueba-con-mas-de-32-caracteres";
    private static readonly DateOnly Today = new(2032, 5, 10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2032, 5, 10, 18, 0, 0, TimeSpan.Zero));
    private readonly FakeN8n _n8n = new();
    private readonly List<Guid> _bookings = [];
    private readonly Guid _endpoint = Guid.CreateVersion7();
    private readonly EphemeralDataProtectionProvider _protection = new();

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        await db.PublishedEvents.IgnoreQueryFilters().ExecuteDeleteAsync();
        db.WebhookEndpoints.Add(new E.WebhookEndpoint
        {
            Id = _endpoint,
            PropertyId = SeedIds.Property,
            Name = "n8n de prueba",
            Url = "https://n8n.example/webhook",
            ProtectedSecret = _protection.CreateProtector(NotificationCenterService.SecretPurpose).Protect("secreto-de-prueba-largo"),
            CreatedAtUtc = DateTime.UtcNow,
            Subscriptions = [.. new[] { "booking.created", "booking.confirmed", "booking.cancelled", "payment.received", "events.private_inquiry_created", "events.confirmed", "events.assigned",
                    DailyEventPublisher.Summary, DailyEventPublisher.EmptyNights, DailyEventPublisher.StrongDates,
                    ReminderPublisher.PrivateEvent, ReminderPublisher.StorageExpiring, "ops.luggage_updated", "ops.unit_ready" }
                .Select(e => new E.WebhookSubscription { WebhookEndpointId = _endpoint, EventType = e })]
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.WebhookDeliveries.IgnoreQueryFilters().Where(d => d.WebhookEndpointId == _endpoint).ExecuteDeleteAsync();
        await db.WebhookEndpoints.IgnoreQueryFilters().Where(e => e.Id == _endpoint).ExecuteDeleteAsync();
        await db.PublishedEvents.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.Notifications.IgnoreQueryFilters().Where(n => n.RelatedEntityId != null && _bookings.Contains(n.RelatedEntityId.Value)).ExecuteDeleteAsync();
        await db.EmailMessages.IgnoreQueryFilters().Where(n => n.RelatedEntityId != null && _bookings.Contains(n.RelatedEntityId.Value)).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.BookingId != null && _bookings.Contains(p.BookingId.Value)).ExecuteDeleteAsync();
        await db.BookingStatusHistory.IgnoreQueryFilters().Where(h => _bookings.Contains(h.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.IgnoreQueryFilters().Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
        await db.Guests.IgnoreQueryFilters().Where(g => g.Email.EndsWith("@automation.test")).ExecuteDeleteAsync();
    }

    /// <summary>La primera pasada solo apunta la hora: instalar esto no avisa de reservas viejas.</summary>
    [Fact]
    public async Task The_first_pass_does_not_look_back()
    {
        await BookingAsync(BookingStatus.Confirmed, Today.AddDays(5), Now.AddHours(-1));

        await PassAsync();
        await PassAsync();

        Assert.Empty(_n8n.Events);
    }

    /// <summary>Crear, confirmar, cobrar y cancelar salen una sola vez cada uno, aunque dos pasadas corran juntas.</summary>
    [Fact]
    public async Task Each_change_reaches_n8n_once()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        var id = await BookingAsync(BookingStatus.Pending, Today.AddDays(5), Now.AddMinutes(-3));
        await ChangeAsync(id, BookingStatus.Pending, BookingStatus.Confirmed, Now.AddMinutes(-2));
        await PaymentAsync(id, 1200m, Now.AddMinutes(-1));
        await ChangeAsync(id, BookingStatus.Confirmed, BookingStatus.Cancelled, Now);

        await Task.WhenAll(PassAsync(), PassAsync());
        await PassAsync();

        Assert.Equal(["booking.cancelled", "booking.confirmed", "booking.created", "payment.received"], _n8n.Events.Order());
        Assert.Contains("\"amount\": 1200", Assert.Single(_n8n.Bodies, b => b.Contains("payment.received")));
        Assert.All(_n8n.Bodies, b => Assert.DoesNotContain("@automation.test", b));
    }

    /// <summary>Un evento privado avisa al entrar y al confirmarse, una vez cada cosa y sin el correo del cliente.</summary>
    [Fact]
    public async Task A_private_event_reaches_n8n_when_it_arrives_and_when_it_is_confirmed()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        var id = Guid.CreateVersion7();
        _bookings.Add(id);
        await using (var db = database.CreateContext())
        {
            db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
            {
                Id = id, PropertyId = SeedIds.Property, EventType = PrivateEventType.Quinceanera, Title = new string('x', 180), DesiredDate = Today.AddDays(40),
                EstimatedGuests = 80, ClientName = "Marta", ClientEmail = "marta@automation.test", Status = InquiryStatus.New, VenueFee = 35000m, CreatedAtUtc = Now
            });
            await db.SaveChangesAsync();
        }

        try
        {
            await PassAsync();
            await PassAsync();
            Assert.Equal(["events.private_inquiry_created"], _n8n.Events);

            await using (var db = database.CreateContext())
                await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InquiryStatus.Confirmed).SetProperty(i => i.ConfirmedAtUtc, Now));

            await PassAsync();
            await PassAsync();
            Assert.Equal(["events.confirmed", "events.private_inquiry_created"], _n8n.Events.Order());
            Assert.All(_n8n.Bodies, b => Assert.DoesNotContain("@automation.test", b));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id).ExecuteDeleteAsync();
        }
    }

    /// <summary>Asignar avisa solo a quien le toca; reasignar avisa a la otra persona, y quien no ve Eventos no deja el aviso sin dueño.</summary>
    [Fact]
    public async Task An_assigned_event_tells_its_coordinator()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        var id = Guid.CreateVersion7();
        _bookings.Add(id);
        await using var db = database.CreateContext();
        db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
        {
            Id = id, PropertyId = SeedIds.Property, EventType = PrivateEventType.Other, CustomTypeName = "Bautizo", Title = "Bautizo de Leo", DesiredDate = Today.AddDays(40),
            EstimatedGuests = 30, ClientName = "Marta", ClientEmail = "marta@automation.test", Status = InquiryStatus.New, CreatedAtUtc = Now
        });
        await db.SaveChangesAsync();

        try
        {
            await PassAsync();
            _time.Advance(TimeSpan.FromMinutes(5));
            await AssignAsync(id, SeedIds.Management);
            await Task.WhenAll(PassAsync(), PassAsync());
            await PassAsync();

            Assert.Equal(["events.assigned", "events.private_inquiry_created"], _n8n.Events.Order());
            var body = Assert.Single(_n8n.Bodies, b => b.Contains("\"events.assigned\""));
            Assert.Contains("\"type\": \"Bautizo\"", body);
            Assert.Contains("\"coordinator\"", body);
            Assert.DoesNotContain("@automation.test", body);

            var alerts = await db.Notifications.IgnoreQueryFilters().AsNoTracking().Where(n => n.RelatedEntityId == id && n.Channel == NotifyChannel.InApp).ToListAsync();
            Assert.Equal(SeedIds.Management, Assert.Single(alerts, n => n.EventType == "events.assigned").TargetUserId);
            Assert.Null(Assert.Single(alerts, n => n.EventType == "events.private_inquiry_created").TargetUserId);
            Assert.Single(await db.Notifications.IgnoreQueryFilters().Where(n => n.RelatedEntityId == id && n.Channel == NotifyChannel.Email && n.EventType == "events.assigned").ToListAsync());

            var mine = await BellAsync(SeedIds.Management);
            var other = await BellAsync(SeedIds.Reception);
            Assert.Contains(mine, a => a.EventKey == "events.assigned");
            Assert.DoesNotContain(other, a => a.EventKey == "events.assigned");
            Assert.Contains(other, a => a.EventKey == "events.private_inquiry_created");

            _time.Advance(TimeSpan.FromMinutes(5));
            await AssignAsync(id, SeedIds.SystemUser);
            await PassAsync();
            Assert.Equal(2, _n8n.Events.Count(e => e == "events.assigned"));
            Assert.Single(await db.Notifications.IgnoreQueryFilters().AsNoTracking()
                .Where(n => n.RelatedEntityId == id && n.Channel == NotifyChannel.InApp && n.EventType == "events.assigned" && n.TargetUserId == null).ToListAsync());
        }
        finally
        {
            await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id).ExecuteDeleteAsync();
        }

        Task AssignAsync(Guid inquiry, Guid person) => db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == inquiry)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.AssignedToUserId, person).SetProperty(i => i.AssignedAtUtc, Now));

        async Task<IReadOnlyList<AuraStay.Web.Features.Notifications.Center.Models.AlertCard>> BellAsync(Guid person) =>
            (await new NotificationCenterService(new Factory(database), new FixedProperty(), _protection,
                new WebhookSender(new Clients(_n8n), NullLogger<WebhookSender>.Instance), TestGuard.Allow, NullLogger<NotificationCenterService>.Instance,
                StaffMailFixture.Mailer(database), StaffMailFixture.Session(person)).GetBellAsync(50, ["events.assigned", "events.private_inquiry_created"])).Alerts;
    }

    /// <summary>Lo que se registró con fecha futura espera a su hora.</summary>
    [Fact]
    public async Task Nothing_dated_in_the_future_is_published()
    {
        await PassAsync();
        await BookingAsync(BookingStatus.Confirmed, Today.AddDays(5), Now.AddDays(1));

        await PassAsync();

        Assert.Empty(_n8n.Events);
    }

    /// <summary>Si n8n no responde, el mismo envío sale después con el mismo contenido.</summary>
    [Fact]
    public async Task A_failed_delivery_is_retried_after_its_wait()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        await BookingAsync(BookingStatus.Confirmed, Today.AddDays(5), Now);
        _n8n.Status = HttpStatusCode.BadGateway;
        await PassAsync();
        _n8n.Status = HttpStatusCode.OK;

        await Retrier().RunAsync();
        Assert.Single(_n8n.Bodies);

        await using (var db = database.CreateContext())
            await db.WebhookDeliveries.IgnoreQueryFilters().Where(d => d.WebhookEndpointId == _endpoint)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.CreatedAtUtc, DateTime.UtcNow.AddMinutes(-3)));

        await Retrier().RunAsync();
        await Retrier().RunAsync();
        Assert.Equal(2, _n8n.Bodies.Count);
        Assert.Equal(_n8n.Bodies[0], _n8n.Bodies[1]);
        Assert.Single(_n8n.Deliveries.Distinct());
    }

    /// <summary>El resumen del día cuenta llegadas, saldo y cabañas libres, y deja fuera el correo del huésped.</summary>
    [Fact]
    public async Task The_day_summary_counts_arrivals_balance_and_free_units()
    {
        var before = await Reader().TodayAsync(SeedIds.Property);
        var id = await BookingAsync(BookingStatus.Confirmed, Today, Now);

        var after = await Reader().TodayAsync(SeedIds.Property);

        Assert.NotNull(before);
        Assert.NotNull(after);
        var arrival = Assert.Single(after.Arrivals);
        Assert.Equal("Ana", arrival.GuestName);
        Assert.Equal(2500m, arrival.Balance);
        Assert.Equal(before.PendingAmount + 2500m, after.PendingAmount);
        Assert.Equal(before.FreeTonight.Count - 1, after.FreeTonight.Count);
        Assert.DoesNotContain(arrival.Unit, after.FreeTonight);
        Assert.Contains(id, _bookings);
    }

    /// <summary>Por la mañana sale un resumen por día, aunque dos pasadas corran juntas, y sin el correo del huésped.</summary>
    [Fact]
    public async Task The_day_summary_goes_out_once_each_morning()
    {
        await BookingAsync(BookingStatus.Confirmed, Today, Now);

        await MorningAsync();
        Assert.Empty(_n8n.Events);

        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 7, 59, 0, TimeSpan.Zero));
        await MorningAsync();
        Assert.Empty(_n8n.Events);

        _time.Advance(TimeSpan.FromMinutes(1));
        await Task.WhenAll(MorningAsync(), MorningAsync());
        await MorningAsync();
        var body = Assert.Single(_n8n.Bodies, b => b.Contains($"\"{DailyEventPublisher.Summary}\""));
        Assert.Contains("\"date\": \"2032-05-11\"", body);
        Assert.Contains("\"freeTonight\"", body);
        Assert.DoesNotContain("@automation.test", body);

        _time.Advance(TimeSpan.FromDays(1));
        await MorningAsync();
        Assert.Equal(2, _n8n.Events.Count(e => e == DailyEventPublisher.Summary));
    }

    /// <summary>Las noches vacías llevan el precio propuesto y respetan el mínimo del dueño, aunque nadie tenga la sesión abierta.</summary>
    [Fact]
    public async Task Empty_nights_go_out_with_their_offer_and_without_a_session()
    {
        var (id, name, before) = await WithMinimumAsync(1m);
        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 9, 0, 0, TimeSpan.Zero));

        try
        {
            await MorningAsync(new NoProperty());
            await MorningAsync(new NoProperty());

            var body = Assert.Single(_n8n.Bodies, b => b.Contains($"\"{DailyEventPublisher.EmptyNights}\""));
            using var json = System.Text.Json.JsonDocument.Parse(body);
            var data = json.RootElement.GetProperty("data");
            Assert.False(string.IsNullOrWhiteSpace(data.GetProperty("property").GetString()));
            var offer = Assert.Single(data.GetProperty("offers").EnumerateArray(), o => o.GetProperty("unit").GetString() == name);
            Assert.Equal("2032-05-11", offer.GetProperty("from").GetString());
            Assert.Equal(8, offer.GetProperty("nights").GetInt32());
            Assert.True(offer.GetProperty("offerPrice").GetDecimal() < offer.GetProperty("currentPrice").GetDecimal());
            Assert.True(offer.GetProperty("offerPrice").GetDecimal() >= offer.GetProperty("minPrice").GetDecimal());
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.Units.IgnoreQueryFilters().Where(u => u.Id == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.MinPrice, before));
        }
    }

    /// <summary>Sin precio mínimo no hay nada que ofrecer, y no se avisa.</summary>
    [Fact]
    public async Task Without_a_minimum_price_nothing_is_offered()
    {
        await using (var db = database.CreateContext())
            Assert.False(await db.Units.IgnoreQueryFilters().AnyAsync(u => u.PropertyId == SeedIds.Property && u.MinPrice != null));
        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 9, 0, 0, TimeSpan.Zero));

        await MorningAsync();

        Assert.DoesNotContain(DailyEventPublisher.EmptyNights, _n8n.Events);
    }

    /// <summary>El equipaje avisa al recibirse y al entregarse, una vez cada cosa y sin el teléfono del huésped.</summary>
    [Fact]
    public async Task Luggage_reaches_n8n_when_it_is_stored_and_when_it_is_delivered()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        var id = Guid.CreateVersion7();
        _bookings.Add(id);
        await using (var db = database.CreateContext())
        {
            db.LuggageTickets.Add(new E.LuggageTicket
            {
                Id = id, PropertyId = SeedIds.Property, Code = "EQ-9901", GuestName = "Marta Salas", GuestPhone = "5550001122",
                StorageRackId = (await db.StorageRacks.IgnoreQueryFilters().FirstAsync(r => r.PropertyId == SeedIds.Property)).Id, ReceivedAtUtc = Now,
                Pieces = [new E.LuggagePiece { Id = Guid.CreateVersion7(), Tag = "TAG-99", Kind = LuggagePieceKind.Suitcase }]
            });
            await db.SaveChangesAsync();
        }

        try
        {
            await Task.WhenAll(PassAsync(), PassAsync());
            Assert.Contains("\"stored\"", Assert.Single(_n8n.Bodies));

            _time.Advance(TimeSpan.FromMinutes(5));
            await using (var db = database.CreateContext())
                await db.LuggageTickets.IgnoreQueryFilters().Where(t => t.Id == id).ExecuteUpdateAsync(s => s.SetProperty(t => t.DeliveredAtUtc, Now));

            await PassAsync();
            await PassAsync();
            Assert.Equal(["ops.luggage_updated", "ops.luggage_updated"], _n8n.Events);
            Assert.Contains("\"delivered\"", _n8n.Bodies[1]);
            Assert.Contains("\"pieces\": 1", _n8n.Bodies[1]);
            Assert.All(_n8n.Bodies, b => Assert.DoesNotContain("5550001122", b));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.LuggagePieces.IgnoreQueryFilters().Where(p => p.LuggageTicketId == id).ExecuteDeleteAsync();
            await db.LuggageTickets.IgnoreQueryFilters().Where(t => t.Id == id).ExecuteDeleteAsync();
        }
    }

    /// <summary>
    /// Una unidad lista avisa una sola vez, un minuto después, para que Deshacer llegue a tiempo. Si volvió a quedar pendiente, no avisa.
    /// </summary>
    [Fact]
    public async Task A_ready_unit_is_announced_once_after_the_undo_window()
    {
        await PassAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        var id = Guid.CreateVersion7();
        var again = Guid.CreateVersion7();
        _bookings.Add(id);
        Guid unit;
        await using (var db = database.CreateContext())
        {
            unit = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted).Select(u => u.Id).FirstAsync();
            db.UnitCleanings.Add(new E.UnitCleaning { Id = id, PropertyId = SeedIds.Property, UnitId = unit, DirtyAtUtc = Now, ReadyAtUtc = Now });
            await db.SaveChangesAsync();
        }

        try
        {
            await PassAsync();
            Assert.Empty(_n8n.Events);

            await using (var db = database.CreateContext())
            {
                db.UnitCleanings.Add(new E.UnitCleaning { Id = again, PropertyId = SeedIds.Property, UnitId = unit, DirtyAtUtc = Now });
                await db.SaveChangesAsync();
            }
            _time.Advance(TimeSpan.FromMinutes(2));
            await PassAsync();
            Assert.Empty(_n8n.Events);

            await using (var db = database.CreateContext())
                await db.UnitCleanings.IgnoreQueryFilters().Where(c => c.Id == again).ExecuteDeleteAsync();
            await Task.WhenAll(PassAsync(), PassAsync());
            await PassAsync();
            Assert.Equal("ops.unit_ready", Assert.Single(_n8n.Events));
            Assert.Contains("\"ready\"", _n8n.Bodies[0]);
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.Notifications.IgnoreQueryFilters().Where(n => n.RelatedEntityId == unit).ExecuteDeleteAsync();
            await db.UnitCleanings.IgnoreQueryFilters().Where(c => c.Id == id || c.Id == again).ExecuteDeleteAsync();
        }
    }

    /// <summary>Un objeto avisa una vez cuando le quedan tres días, y no si ya se entregó o le falta más.</summary>
    [Fact]
    public async Task A_lost_item_about_to_expire_is_announced_once()
    {
        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 9, 0, 0, TimeSpan.Zero));
        var ids = new[] { Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7() };
        _bookings.AddRange(ids);
        await using (var db = database.CreateContext())
        {
            var category = (await db.Categories.IgnoreQueryFilters().FirstAsync(c => c.PropertyId == SeedIds.Property && c.Catalog == CategoryCatalog.LostItems)).Id;
            E.LostItem Item(int i, int daysLeft) => new()
            {
                Id = ids[i], PropertyId = SeedIds.Property, Code = $"OP-990{i}", Description = "Lentes de sol", CategoryId = category, Area = "Alberca",
                FoundBy = "Recepción", FoundAtUtc = Now.AddDays(daysLeft - 30), RetentionDays = 30, StorageLocation = "Estante B"
            };
            var claimed = Item(2, 2);
            claimed.ClaimedAtUtc = Now;
            claimed.DeliveryMethod = LostItemDelivery.InPerson;
            claimed.ReceivedBy = "Marta";
            claimed.ReceiverIdentification = "INE";
            db.LostItems.AddRange(Item(0, 3), Item(1, 4), claimed);
            await db.SaveChangesAsync();
        }

        try
        {
            await Task.WhenAll(MorningAsync(), MorningAsync());
            await MorningAsync();
            var body = Assert.Single(_n8n.Bodies, b => b.Contains($"\"{ReminderPublisher.StorageExpiring}\""));
            Assert.Contains("OP-9900", body);
            Assert.Contains("\"daysRemaining\": 3", body);

            for (var day = 0; day < 9; day++)
            {
                _time.Advance(TimeSpan.FromDays(1));
                await PassAsync();
                await MorningAsync();
            }

            Assert.Equal(2, _n8n.Events.Count(e => e == ReminderPublisher.StorageExpiring));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.LostItems.IgnoreQueryFilters().Where(i => ids.Contains(i.Id)).ExecuteDeleteAsync();
        }
    }

    /// <summary>Una solicitud avisa tras 24 horas sin respuesta y, ya confirmada, a siete días de la fecha. El aviso dice lo que falta por cobrar y por hacer.</summary>
    [Fact]
    public async Task A_private_event_is_announced_while_it_waits_and_when_it_is_near()
    {
        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 9, 0, 0, TimeSpan.Zero));
        var id = Guid.CreateVersion7();
        _bookings.Add(id);
        await using (var db = database.CreateContext())
        {
            db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
            {
                Id = id, PropertyId = SeedIds.Property, EventType = PrivateEventType.Wedding, Title = "Boda de Marta", DesiredDate = new DateOnly(2032, 5, 20), Nights = 2,
                EstimatedGuests = 60, ClientName = "Marta", ClientEmail = "marta@automation.test", ClientPhone = "5550001122", Status = InquiryStatus.New,
                VenueFee = 1000m, TaxRatePercent = 16m, CreatedAtUtc = Now.AddHours(-23),
                Tasks = [new E.InquiryTask { Id = Guid.CreateVersion7(), Name = "Menú definitivo", SortOrder = 1 },
                    new E.InquiryTask { Id = Guid.CreateVersion7(), Name = "Lista de invitados", IsDone = true, SortOrder = 2 }],
                Guests = [new E.InquiryGuest { Id = Guid.CreateVersion7(), Name = "Ana", ExtraAdults = 1, ExtraMinors = 2, SortOrder = 1 }]
            });
            await db.SaveChangesAsync();
        }

        try
        {
            await MorningAsync(new NoProperty());
            Assert.DoesNotContain(ReminderPublisher.PrivateEvent, _n8n.Events);

            _time.Advance(TimeSpan.FromHours(1));
            await Task.WhenAll(MorningAsync(new NoProperty()), MorningAsync(new NoProperty()));
            using (var waiting = System.Text.Json.JsonDocument.Parse(Assert.Single(_n8n.Bodies, b => b.Contains($"\"{ReminderPublisher.PrivateEvent}\""))))
            {
                var data = waiting.RootElement.GetProperty("data");
                Assert.Equal("waiting", data.GetProperty("stage").GetString());
                Assert.Equal(24, data.GetProperty("hoursWaiting").GetInt32());
                Assert.Equal(data.GetProperty("totalUnits").GetInt32(), data.GetProperty("freeUnits").GetArrayLength());
                Assert.All(data.GetProperty("freeUnits").EnumerateArray(), u => Assert.True(u.GetProperty("price").GetDecimal() > 0m));
            }

            await using (var db = database.CreateContext())
                await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InquiryStatus.Confirmed).SetProperty(i => i.ConfirmedAtUtc, Now));

            _time.Advance(TimeSpan.FromDays(1));
            await MorningAsync();
            Assert.Single(_n8n.Events, e => e == ReminderPublisher.PrivateEvent);

            for (var day = 0; day < 9; day++)
            {
                _time.Advance(TimeSpan.FromDays(1));
                await PassAsync();
                await MorningAsync();
            }

            var bodies = _n8n.Bodies.Where(b => b.Contains($"\"{ReminderPublisher.PrivateEvent}\"")).ToList();
            Assert.Equal(2, bodies.Count);
            using var near = System.Text.Json.JsonDocument.Parse(bodies[1]);
            var upcoming = near.RootElement.GetProperty("data");
            Assert.Equal("upcoming", upcoming.GetProperty("stage").GetString());
            Assert.Equal(7, upcoming.GetProperty("daysLeft").GetInt32());
            Assert.Equal(4, upcoming.GetProperty("guestsListed").GetInt32());
            Assert.Equal(1160m, upcoming.GetProperty("balance").GetDecimal());
            Assert.Equal("Menú definitivo", Assert.Single(upcoming.GetProperty("pending").EnumerateArray()).GetString());
            Assert.All(bodies, b => Assert.DoesNotContain("@automation.test", b));
            Assert.All(bodies, b => Assert.DoesNotContain("5550001122", b));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.InquiryTasks.IgnoreQueryFilters().Where(t => t.InquiryId == id).ExecuteDeleteAsync();
            await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == id).ExecuteDeleteAsync();
        }
    }

    /// <summary>Las fechas fuertes salen una vez por semana con el precio que propone Oportunidades, sin pasar del máximo.</summary>
    [Fact]
    public async Task Strong_dates_go_out_once_a_week_within_the_maximum()
    {
        _time.SetUtcNow(new DateTimeOffset(2032, 5, 11, 9, 0, 0, TimeSpan.Zero));
        var fair = Guid.CreateVersion7();
        Guid unit;
        string name;
        decimal? before;
        await using (var db = database.CreateContext())
        {
            var row = await UnitAsync(db);
            (unit, name, before) = (row.Id, row.Name, row.MaxPrice);
            var max = row.BasePrice * 1.2m;
            await db.Units.IgnoreQueryFilters().Where(u => u.Id == unit).ExecuteUpdateAsync(s => s.SetProperty(u => u.MaxPrice, max));
            db.LocalEvents.Add(new E.LocalEvent { Id = fair, PropertyId = SeedIds.Property, Name = "Feria de prueba", StartDate = new(2032, 6, 8), ThroughDate = new(2032, 6, 10), Demand = DemandLevel.High });
            await db.SaveChangesAsync();
        }

        try
        {
            await Task.WhenAll(MorningAsync(new NoProperty()), MorningAsync(new NoProperty()));
            _time.Advance(TimeSpan.FromDays(5));
            await MorningAsync(new NoProperty());

            var body = Assert.Single(_n8n.Bodies, b => b.Contains($"\"{DailyEventPublisher.StrongDates}\""));
            using var json = System.Text.Json.JsonDocument.Parse(body);
            var offer = Assert.Single(json.RootElement.GetProperty("data").GetProperty("offers").EnumerateArray(), o => o.GetProperty("name").GetString() == "Feria de prueba");
            Assert.Equal(name, offer.GetProperty("unit").GetString());
            Assert.Equal("2032-06-08", offer.GetProperty("from").GetString());
            Assert.True(offer.GetProperty("offerPrice").GetDecimal() > offer.GetProperty("currentPrice").GetDecimal());
            Assert.True(offer.GetProperty("offerPrice").GetDecimal() <= offer.GetProperty("maxPrice").GetDecimal());

            _time.Advance(TimeSpan.FromDays(1));
            await MorningAsync(new NoProperty());
            Assert.Equal(2, _n8n.Events.Count(e => e == DailyEventPublisher.StrongDates));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.LocalEvents.IgnoreQueryFilters().Where(e => e.Id == fair).ExecuteDeleteAsync();
            await db.Units.IgnoreQueryFilters().Where(u => u.Id == unit).ExecuteUpdateAsync(s => s.SetProperty(u => u.MaxPrice, before));
        }
    }

    /// <summary>Una reserva parte el hueco en dos; una cancelada no.</summary>
    [Fact]
    public async Task Free_nights_leave_out_what_is_sold()
    {
        await BookingAsync(BookingStatus.Confirmed, Today.AddDays(3), Now);
        await BookingAsync(BookingStatus.Cancelled, Today.AddDays(8), Now);
        await using var db = database.CreateContext();
        var unit = (await UnitAsync(db)).Name;

        var free = await Reader().FreeNightsAsync(SeedIds.Property, 14);

        Assert.NotNull(free);
        Assert.Equal([(0, 3), (5, 14)], free.Gaps.Where(g => g.Unit == unit)
            .Select(g => (g.From.DayNumber - Today.DayNumber, g.To.DayNumber - Today.DayNumber)));
    }

    /// <summary>Por HTTP: sin clave no entra, con clave lee, y sin configurar no existe.</summary>
    [Fact]
    public async Task The_connection_needs_the_key()
    {
        await using var app = await ServerAsync(Key);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        var url = $"/api/automation/{SeedIds.Property}/today";

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(url)).StatusCode);

        client.DefaultRequestHeaders.Add(AutomationEndpoints.KeyHeader, Key);
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"freeTonight\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/automation/{SeedIds.Property}/free-nights?days=7")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/automation/{Guid.NewGuid()}/today")).StatusCode);

        await using var off = await ServerAsync("");
        using var other = new HttpClient { BaseAddress = new Uri(off.Urls.First()) };
        other.DefaultRequestHeaders.Add(AutomationEndpoints.KeyHeader, Key);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
    }

    private async Task<WebApplication> ServerAsync(string key)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.Configure<AutomationOptions>(o => o.ApiKey = key);
        builder.Services.AddScoped(_ => Reader());
        var app = builder.Build();
        app.MapAutomation();
        await app.StartAsync();
        return app;
    }

    private Task<int> PassAsync() =>
        new BookingEventPublisher(new Factory(database), Emitter(), _time, NullLogger<BookingEventPublisher>.Instance).RunAsync(SeedIds.Property);

    private EventEmitter Emitter() => new(new Factory(database), Center(), NullLogger<EventEmitter>.Instance);

    private Task<int> MorningAsync(ITenantContext? tenant = null)
    {
        var factory = new Factory(database, tenant);
        return new DailyEventPublisher(factory, Emitter(), Center(), Reader(),
            new OpportunityService(factory, tenant ?? new FixedProperty(), TestGuard.Allow, StaffMailFixture.Session(), _time),
            new ReminderPublisher(factory, Emitter(), _time), _time,
            NullLogger<DailyEventPublisher>.Instance).RunAsync(SeedIds.Property);
    }

    private async Task<(Guid Id, string Name, decimal? Min)> WithMinimumAsync(decimal? minimum)
    {
        await using var db = database.CreateContext();
        var unit = await UnitAsync(db);
        var before = unit.MinPrice;
        await db.Units.IgnoreQueryFilters().Where(u => u.Id == unit.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.MinPrice, minimum));
        return (unit.Id, unit.Name, before);
    }

    private AutomationReader Reader()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        return new(new Factory(database), _time);
    }

    private NotificationCenterService Center() => new(new Factory(database), new FixedProperty(), _protection,
        new WebhookSender(new Clients(_n8n), NullLogger<WebhookSender>.Instance), TestGuard.Allow,
        NullLogger<NotificationCenterService>.Instance, StaffMailFixture.Mailer(database), StaffMailFixture.Session());

    private WebhookRetrier Retrier() => new(new Factory(database), _protection,
        new WebhookSender(new Clients(_n8n), NullLogger<WebhookSender>.Instance), NullLogger<WebhookRetrier>.Instance);

    private static Task<E.Unit> UnitAsync(AppDbContext db) =>
        db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active).OrderBy(u => u.Name).FirstAsync();

    private async Task<Guid> BookingAsync(BookingStatus status, DateOnly checkIn, DateTime changedAt)
    {
        await using var db = database.CreateContext();
        var id = Guid.CreateVersion7();
        var guest = new E.Guest { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, FirstName = "Ana", LastName = "—", Email = $"{id:N}@automation.test", CreatedAtUtc = changedAt };
        db.Guests.Add(guest);
        db.Bookings.Add(new E.Booking
        {
            Id = id,
            PropertyId = SeedIds.Property,
            UnitId = (await UnitAsync(db)).Id,
            GuestId = guest.Id,
            BookingCode = $"AUT-{id.ToString("N")[^14..]}",
            Source = BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(2),
            Adults = 2,
            Status = status,
            Currency = "MXN",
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

    private async Task ChangeAsync(Guid booking, BookingStatus from, BookingStatus to, DateTime at)
    {
        await using var db = database.CreateContext();
        db.BookingStatusHistory.Add(new E.BookingStatusHistory { Id = Guid.CreateVersion7(), BookingId = booking, FromStatus = from, ToStatus = to, ChangedAtUtc = at });
        await db.SaveChangesAsync();
    }

    private async Task PaymentAsync(Guid booking, decimal amount, DateTime at)
    {
        await using var db = database.CreateContext();
        db.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(new DateTimeOffset(at)),
            PropertyId = SeedIds.Property,
            BookingId = booking,
            Provider = PaymentProvider.Transfer,
            PaymentType = PaymentType.Deposit,
            Amount = amount,
            Currency = "MXN",
            Status = PaymentStatus.Succeeded,
            PaidAtUtc = at.Date
        });
        await db.SaveChangesAsync();
    }

    private sealed class Factory(SqlTestDatabase database, ITenantContext? tenant = null) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => tenant is null
            ? database.CreateContext()
            : new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(database.ConnectionString).Options, tenant);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }

    /// <summary>El trabajo en segundo plano, que no tiene propiedad en la sesión.</summary>
    private sealed class NoProperty : ITenantContext
    {
        public Guid? PropertyId => null;
        public bool IsSuperAdmin => false;
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>Un n8n que apunta lo que recibe. Los webhooks sembrados van a otros destinos y no cuentan.</summary>
    private sealed class FakeN8n : HttpMessageHandler
    {
        private readonly Lock _gate = new();

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public List<string> Events { get; } = [];
        public List<string> Bodies { get; } = [];
        public List<string> Deliveries { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host != "n8n.example")
                return new HttpResponseMessage(HttpStatusCode.OK);

            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            lock (_gate)
            {
                Events.Add(request.Headers.GetValues(NotificationRules.EventHeader).Single());
                Deliveries.Add(request.Headers.GetValues(NotificationRules.DeliveryHeader).Single());
                Bodies.Add(body);
            }

            return new HttpResponseMessage(Status);
        }
    }
}
