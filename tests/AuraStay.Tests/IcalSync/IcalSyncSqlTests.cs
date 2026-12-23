using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Text;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.IcalSync.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.IcalSync;

/// <summary>
/// La sincronización iCal contra SQL Server, con una OTA de mentira.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class IcalSyncSqlTests(SqlTestDatabase database)
{
    private const string FeedUrl = "https://ota.example.com/calendar/unit.ics";

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);
    private static DateOnly Far(int offset) => Today.AddDays(400 + offset);

    /// <summary>
    /// La primera vuelta crea los bloqueos «Calendario de OTA»; la segunda
    /// deja solo los que la OTA sigue declarando, con sus fechas nuevas.
    /// </summary>
    [Fact]
    public async Task An_import_writes_external_blocks_and_a_resync_replaces_them()
    {
        var (unitId, feedId) = await FeedAsync(0);
        var ota = new FakeOta();
        var sync = Sync(ota);

        ota.Calendar = Ics(("e1", Far(0), Far(3)), ("e2", Far(10), Far(12)));
        var first = await sync.SyncAsync(feedId);

        Assert.True(first.Ok);
        Assert.Equal(2, first.Events);
        Assert.Equal([(Far(0), Far(3)), (Far(10), Far(12))], await BlocksAsync(feedId));

        ota.Calendar = Ics(("e1", Far(1), Far(4)), ("e3", Far(20), Far(21)));
        await sync.SyncAsync(feedId);

        Assert.Equal([(Far(1), Far(4)), (Far(20), Far(21))], await BlocksAsync(feedId));

        await using var db = database.CreateContext();
        var feed = await db.IcalFeeds.SingleAsync(f => f.Id == feedId);
        Assert.Equal(D.SyncStatus.Ok, feed.LastSyncStatus);
        Assert.Equal(2, feed.LastEventCount);
        Assert.All(await db.ManualBlocks.Where(m => m.IcalFeedId == feedId).ToListAsync(), m =>
        {
            Assert.Equal(D.BlockKind.ExternalIcal, m.Reason);
            Assert.Equal(unitId, m.UnitId);
            Assert.True(m.ExportToIcal);
        });
    }

    /// <summary>
    /// Si la OTA no contesta, lo importado la última vez se queda: liberar
    /// esas noches abriría la puerta a venderlas dos veces.
    /// </summary>
    [Fact]
    public async Task A_failed_download_keeps_the_previous_blocks()
    {
        var (_, feedId) = await FeedAsync(1);
        var ota = new FakeOta { Calendar = Ics(("e1", Far(30), Far(33))) };
        var sync = Sync(ota);
        await sync.SyncAsync(feedId);

        ota.Status = HttpStatusCode.ServiceUnavailable;
        var outcome = await sync.SyncAsync(feedId);

        Assert.False(outcome.Ok);
        Assert.Contains("503", outcome.Error);
        Assert.Equal([(Far(30), Far(33))], await BlocksAsync(feedId));

        await using var db = database.CreateContext();
        Assert.Equal(D.SyncStatus.Error, (await db.IcalFeeds.SingleAsync(f => f.Id == feedId)).LastSyncStatus);
    }

    /// <summary>
    /// Lo que la OTA vendió encima de una reserva propia se bloquea igual,
    /// pero se avisa con el folio: es una sobreventa que alguien tiene que ver.
    /// </summary>
    [Fact]
    public async Task An_import_over_an_own_booking_is_flagged()
    {
        var (unitId, feedId) = await FeedAsync(2);
        var code = await BookingAsync(unitId, Far(40), Far(43));

        var outcome = await Sync(new FakeOta { Calendar = Ics(("e1", Far(41), Far(42))) }).SyncAsync(feedId);

        Assert.True(outcome.Ok);
        Assert.Equal([code], outcome.Conflicts);
        Assert.Single(await BlocksAsync(feedId));

        await using var db = database.CreateContext();
        var feed = await db.IcalFeeds.SingleAsync(f => f.Id == feedId);
        Assert.Equal(D.SyncStatus.Ok, feed.LastSyncStatus);
        Assert.Contains(code, feed.LastSyncError);
    }

    /// <summary>
    /// El .ics público lleva todas las noches ocupadas, sin el tope de antes,
    /// y nada cancelado ni interno. Un token equivocado no devuelve nada.
    /// </summary>
    [Fact]
    public async Task The_export_has_every_future_busy_night()
    {
        var (unitId, _) = await FeedAsync(3);
        var token = await TokenAsync(unitId);

        var codes = new List<Guid>();
        for (var i = 0; i < 8; i++)
            codes.Add(await BookingIdAsync(unitId, Far(50 + i * 3), Far(52 + i * 3)));

        var cancelled = await BookingIdAsync(unitId, Far(80), Far(81), D.BookingStatus.Cancelled);
        var blocks = new List<Guid>();
        for (var i = 0; i < 3; i++)
            blocks.Add(await BlockAsync(unitId, Far(90 + i * 2), Far(91 + i * 2), exportToIcal: true));
        var hidden = await BlockAsync(unitId, Far(100), Far(101), exportToIcal: false);

        var calendar = await IcalFeedSync.ExportAsync(new Factory(database), unitId, token);

        Assert.NotNull(calendar);
        Assert.All(codes, id => Assert.Contains($"UID:booking-{id:N}@aurastay", calendar));
        Assert.All(blocks, id => Assert.Contains($"UID:block-{id:N}@aurastay", calendar));
        Assert.DoesNotContain($"{cancelled:N}", calendar);
        Assert.DoesNotContain($"{hidden:N}", calendar);
        Assert.DoesNotContain("TST-", calendar);

        Assert.Null(await IcalFeedSync.ExportAsync(new Factory(database), unitId, "otro-token"));
    }

    /// <summary>
    /// Borrar el feed suelta sus bloqueos futuros: nadie los volverá a
    /// declarar, y se quedarían bloqueando para siempre.
    /// </summary>
    [Fact]
    public async Task Deleting_a_feed_removes_its_future_blocks()
    {
        var (_, feedId) = await FeedAsync(4);
        var sync = Sync(new FakeOta { Calendar = Ics(("e1", Far(110), Far(112))) });
        await sync.SyncAsync(feedId);

        await using (var db = database.CreateContext())
        {
            var service = new IcalSyncService(new Factory(database), new FixedProperty(), sync, AuraStay.Tests.Support.TestGuard.Allow, NullLogger<IcalSyncService>.Instance);
            await service.DeleteAsync(feedId);
        }

        await using var check = database.CreateContext();
        Assert.False(await check.IcalFeeds.AnyAsync(f => f.Id == feedId));
        Assert.False(await check.ManualBlocks.AnyAsync(m => m.IcalFeedId == feedId || (m.StartDate == Far(110) && m.Reason == D.BlockKind.ExternalIcal)));
    }

    /// <summary>
    /// Una dirección que lleva a la red interna no se descarga: la barrera
    /// está al abrir el socket, como en los webhooks.
    /// </summary>
    [Fact]
    public async Task An_internal_address_is_never_downloaded()
    {
        var real = new HttpClient(new SocketsHttpHandler { ConnectCallback = WebhookSender.ConnectPublicOnlyAsync });
        var sync = new IcalFeedSync(new Factory(database), new Clients(real), new RecordedAlerts(), NullLogger<IcalFeedSync>.Instance);

        var probe = await sync.ProbeAsync("https://127.0.0.1/calendar.ics");

        Assert.False(probe.Ok);
        Assert.Contains("Destino no permitido", probe.Message);
    }

    /// <summary>
    /// Un feed caído avisa una vez, no en cada vuelta; al volver a funcionar
    /// avisa que se recuperó.
    /// </summary>
    [Fact]
    public async Task A_failing_feed_alerts_once_and_again_when_it_recovers()
    {
        var (_, feedId) = await FeedAsync(5);
        var alerts = new RecordedAlerts();
        var ota = new FakeOta { Calendar = Ics(("e1", Far(120), Far(122))) };
        var sync = Sync(ota, alerts);

        await sync.SyncAsync(feedId);
        ota.Status = HttpStatusCode.Unauthorized;
        await sync.SyncAsync(feedId);
        await sync.SyncAsync(feedId);
        ota.Status = HttpStatusCode.OK;
        await sync.SyncAsync(feedId);

        Assert.Equal(["synced:1", "failed", "synced:1"], alerts.Seen);
        Assert.Contains("401", alerts.LastError);
    }

    /// <summary>Una sobreventa avisa al aparecer, no en cada vuelta en que sigue ahí.</summary>
    [Fact]
    public async Task An_overbooking_alerts_once_while_it_stays_the_same()
    {
        var (unitId, feedId) = await FeedAsync(6);
        var code = await BookingAsync(unitId, Far(130), Far(133));
        var alerts = new RecordedAlerts();
        var sync = Sync(new FakeOta { Calendar = Ics(("e1", Far(131), Far(132))) }, alerts);

        await sync.SyncAsync(feedId);
        await sync.SyncAsync(feedId);

        Assert.Equal(["synced:1", $"overbooking:{code}"], alerts.Seen);
    }

    /// <summary>
    /// El aviso real llega a la campana de la propiedad, con el feed como
    /// registro relacionado, sin sesión de personal.
    /// </summary>
    [Fact]
    public async Task The_error_reaches_the_notification_center_without_a_session()
    {
        var (_, feedId) = await FeedAsync(7);

        await using (var db = database.CreateContext())
        {
            var center = new NotificationCenterService(new Factory(database), new FixedProperty(),
                new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider(),
                new WebhookSender(new Clients(new HttpClient(new FakeOta())), NullLogger<WebhookSender>.Instance),
                AuraStay.Tests.Support.TestGuard.Allow, NullLogger<NotificationCenterService>.Instance, StaffMailFixture.Mailer(database), StaffMailFixture.Session());

            var alerts = new IcalAlerts(center, NullLogger<IcalAlerts>.Instance);
            var sync = Sync(new FakeOta { Status = HttpStatusCode.NotFound }, alerts);

            Assert.False((await sync.SyncAsync(feedId)).Ok);
        }

        await using var check = database.CreateContext();
        var alert = await check.Notifications.SingleAsync(n => n.RelatedEntityId == feedId && n.Channel == D.NotifyChannel.InApp);
        Assert.Equal(IcalAlerts.ErrorEvent, alert.EventType);
        Assert.Equal(SeedIds.Property, alert.PropertyId);
        Assert.StartsWith("No se pudo sincronizar Otra", alert.Title);

        var mails = await check.Notifications
            .Where(n => n.RelatedEntityId == feedId && n.Channel == D.NotifyChannel.Email)
            .ToListAsync();
        Assert.NotEmpty(mails);
        Assert.All(mails, n => Assert.Equal(D.NotifyStatus.Sent, n.Status));

        var queued = await check.EmailMessages.IgnoreQueryFilters()
            .Where(m => m.RelatedEntityId == feedId && m.Kind == StaffAlertMailer.Kind)
            .Select(m => m.ToAddress)
            .ToListAsync();
        Assert.Equal(mails.Select(n => n.Recipient).Order(), queued.Order());
    }

    /// <summary>Apunta qué avisos se pidieron, en orden.</summary>
    private sealed class RecordedAlerts : IIcalAlerts
    {
        public List<string> Seen { get; } = [];
        public string? LastError { get; private set; }

        public Task FailedAsync(IcalAlertFeed feed, string error, CancellationToken ct = default)
        {
            Seen.Add("failed");
            LastError = error;
            return Task.CompletedTask;
        }

        public Task OverbookingAsync(IcalAlertFeed feed, IReadOnlyList<string> bookingCodes, CancellationToken ct = default)
        {
            Seen.Add($"overbooking:{string.Join(",", bookingCodes)}");
            return Task.CompletedTask;
        }

        public Task SyncedAsync(IcalAlertFeed feed, int events, CancellationToken ct = default)
        {
            Seen.Add($"synced:{events}");
            return Task.CompletedTask;
        }
    }

    private IcalFeedSync Sync(FakeOta ota, IIcalAlerts? alerts = null) =>
        new(new Factory(database), new Clients(new HttpClient(ota)), alerts ?? new RecordedAlerts(), NullLogger<IcalFeedSync>.Instance);

    private static string Ics(params (string Uid, DateOnly From, DateOnly To)[] events)
    {
        var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//OTA//Prueba//ES\r\n");

        foreach (var (uid, from, to) in events)
            sb.Append($"BEGIN:VEVENT\r\nUID:{uid}@ota.example\r\nDTSTART;VALUE=DATE:{from:yyyyMMdd}\r\nDTEND;VALUE=DATE:{to:yyyyMMdd}\r\nSUMMARY:Reserved\r\nEND:VEVENT\r\n");

        return sb.Append("END:VCALENDAR\r\n").ToString();
    }

    /// <summary>Un feed «Otra» nuevo sobre la unidad número <paramref name="index"/>.</summary>
    /// <summary>
    /// La tarjeta de bloqueos externos suma las noches de los próximos treinta días,
    /// recortando el bloqueo que se sale de la ventana.
    /// </summary>
    [Fact]
    public async Task External_nights_ahead_count_only_the_next_thirty_days()
    {
        Guid unitId;
        await using (var seed = database.CreateContext())
            unitId = await seed.Units.Where(u => u.PropertyId == SeedIds.Property).OrderBy(u => u.Name).Select(u => u.Id).FirstAsync();
        var service = new IcalSyncService(new Factory(database), new FixedProperty(), Sync(new FakeOta()), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<IcalSyncService>.Instance);
        var before = await service.KpisAsync();

        var near = await BlockAsync(unitId, Today.AddDays(2), Today.AddDays(5), exportToIcal: false, D.BlockKind.ExternalIcal);
        var edge = await BlockAsync(unitId, Today.AddDays(28), Today.AddDays(33), exportToIcal: false, D.BlockKind.ExternalIcal);
        try
        {
            var after = await service.KpisAsync();

            Assert.Equal(before.ExternalBlocks + 2, after.ExternalBlocks);
            Assert.Equal(before.ExternalNightsAhead + 5, after.ExternalNightsAhead);
            Assert.True(after.ExternalUnitsAhead >= 1);
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.ManualBlocks.Where(m => m.Id == near || m.Id == edge).ExecuteDeleteAsync();
        }
    }

    private async Task<(Guid UnitId, Guid FeedId)> FeedAsync(int index)
    {
        await using var db = database.CreateContext();
        var unit = await db.Units.Where(u => u.PropertyId == SeedIds.Property)
            .OrderBy(u => u.Name).Skip(index).Select(u => u.Id).FirstAsync();

        var feed = new E.IcalFeed
        {
            Id = Guid.NewGuid(),
            PropertyId = SeedIds.Property,
            UnitId = unit,
            Platform = D.IcalPlatform.Other,
            ImportUrl = FeedUrl,
            IsActive = true,
            ExportToken = Guid.NewGuid().ToString("N")
        };

        db.IcalFeeds.Add(feed);
        await db.SaveChangesAsync();

        return (unit, feed.Id);
    }

    private async Task<List<(DateOnly, DateOnly)>> BlocksAsync(Guid feedId)
    {
        await using var db = database.CreateContext();
        var rows = await db.ManualBlocks.Where(m => m.IcalFeedId == feedId)
            .OrderBy(m => m.StartDate).Select(m => new { m.StartDate, m.EndDate }).ToListAsync();

        return [.. rows.Select(r => (r.StartDate, r.EndDate))];
    }

    private async Task<string> TokenAsync(Guid unitId)
    {
        await using var db = database.CreateContext();
        var unit = await db.Units.SingleAsync(u => u.Id == unitId);
        unit.IcalExportToken ??= Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();

        return unit.IcalExportToken;
    }

    private async Task<string> BookingAsync(Guid unitId, DateOnly from, DateOnly to)
    {
        var id = await BookingIdAsync(unitId, from, to);
        await using var db = database.CreateContext();

        return await db.Bookings.Where(b => b.Id == id).Select(b => b.BookingCode).SingleAsync();
    }

    private async Task<Guid> BookingIdAsync(Guid unitId, DateOnly from, DateOnly to, D.BookingStatus status = D.BookingStatus.Confirmed)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            BookingCode = $"TST-{Guid.NewGuid():N}"[..20],
            Source = D.BookingSource.Manual,
            CheckIn = from,
            CheckOut = to,
            Adults = 2,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 1000m,
            TotalAmount = 1000m,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        return booking.Id;
    }

    private async Task<Guid> BlockAsync(Guid unitId, DateOnly from, DateOnly to, bool exportToIcal, D.BlockKind reason = D.BlockKind.Maintenance)
    {
        await using var db = database.CreateContext();
        var block = new E.ManualBlock
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            StartDate = from,
            EndDate = to,
            Reason = reason,
            ExportToIcal = exportToIcal,
            CreatedByUserId = SeedIds.Management,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.ManualBlocks.Add(block);
        await db.SaveChangesAsync();

        return block.Id;
    }

    /// <summary>Una OTA que responde lo que la prueba le diga.</summary>
    private sealed class FakeOta : HttpMessageHandler
    {
        public string Calendar { get; set; } = "";
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Calendar, Encoding.UTF8, "text/calendar") });
    }

    private sealed class Clients(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
