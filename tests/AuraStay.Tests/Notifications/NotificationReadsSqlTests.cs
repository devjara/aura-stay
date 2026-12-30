using System.Net;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Notifications;

/// <summary>
/// Leído por persona, contra SQL Server: lo que marca una no se lo quita a otra.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class NotificationReadsSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string LostItem = "ops.lost_item_found";
    private readonly Guid _related = Guid.NewGuid();
    private readonly Guid _ana = Guid.NewGuid();
    private readonly Guid _luis = Guid.NewGuid();

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        db.Users.AddRange(Person(_ana, DateTime.UtcNow.AddDays(-2)), Person(_luis, DateTime.UtcNow.AddDays(-2)));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Notifications.IgnoreQueryFilters().Where(n => n.RelatedEntityId == _related).ExecuteDeleteAsync();
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == _ana || u.Id == _luis).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Ana lo lee y deja de contarle; a Luis le sigue saliendo. Devolverlo a sin leer también es solo suyo.
    /// </summary>
    [Fact]
    public async Task Reading_an_alert_does_not_read_it_for_the_rest()
    {
        var id = await AddAsync(LostItem, DateTime.UtcNow);

        await Center(_ana).SetReadAsync(id, true);
        await Center(_ana).SetReadAsync(id, true);

        Assert.True(await IsReadAsync(_ana, id));
        Assert.False(await IsReadAsync(_luis, id));

        await Center(_luis).MarkAllReadAsync([LostItem]);
        await Center(_ana).SetReadAsync(id, false);

        Assert.False(await IsReadAsync(_ana, id));
        Assert.True(await IsReadAsync(_luis, id));
        Assert.Equal(0, (await Center(_luis).GetBellAsync(50, [LostItem])).Unread);
    }

    /// <summary>
    /// Quien entra hoy no se encuentra sin leer todo lo que pasó antes de que existiera su cuenta.
    /// </summary>
    [Fact]
    public async Task Alerts_older_than_the_account_count_as_read()
    {
        var id = await AddAsync(LostItem, DateTime.UtcNow.AddDays(-5));

        Assert.True((await Center(_ana).GetAlertsAsync()).Single(a => a.Id == id).IsRead);
    }

    /// <summary>
    /// El centro completo no enseña el pedido de Housekeeping: es el mismo que ya cuenta Atención al huésped.
    /// </summary>
    [Fact]
    public async Task The_full_center_skips_the_housekeeping_copy()
    {
        var id = await AddAsync(HousekeepingOrders.Event, DateTime.UtcNow);

        Assert.DoesNotContain(await Center(_ana).GetAlertsAsync(), a => a.Id == id);
        Assert.Contains((await Center(_ana).GetBellAsync(50, [HousekeepingOrders.Event])).Alerts, a => a.Id == id);
    }

    /// <summary>
    /// Mientras nadie lea el aviso, repetirlo no llena la campana; en cuanto alguien lo lee, vuelve a avisar.
    /// </summary>
    [Fact]
    public async Task An_unread_alert_is_not_repeated()
    {
        var alerts = new StaffAlerts(new SqlContextFactory(database), Center(null), new AuraStay.Web.Common.Live.LiveFeed(NullLogger<AuraStay.Web.Common.Live.LiveFeed>.Instance), NullLogger<StaffAlerts>.Instance);
        var alert = new StaffAlert(LostItem, "Objeto perdido hallado", "Sombrero", "OP-9999", _related, new { itemCode = "OP-9999" });

        await alerts.RaiseAsync(SeedIds.Property, alert);
        await alerts.RaiseAsync(SeedIds.Property, alert);
        var first = Assert.Single(await RaisedAsync());

        await Center(_ana).SetReadAsync(first, true);
        await alerts.RaiseAsync(SeedIds.Property, alert);
        Assert.Equal(2, (await RaisedAsync()).Count);

        await alerts.RaiseAsync(SeedIds.Property, alert with { Repeats = true });
        Assert.Equal(3, (await RaisedAsync()).Count);
    }

    /// <summary>
    /// La comanda no suena en Recepción aunque vea todo el centro, y el platillo listo solo llega a quien lo pidió.
    /// </summary>
    [Fact]
    public async Task Kitchen_alerts_only_ring_for_who_they_are_meant()
    {
        var sent = await AddAsync(TableAlerts.OrderSent, DateTime.UtcNow);
        var ready = await AddAsync(TableAlerts.OrderReady, DateTime.UtcNow);
        await using (var db = database.CreateContext())
            await db.Notifications.IgnoreQueryFilters().Where(n => n.Id == ready).ExecuteUpdateAsync(s => s.SetProperty(n => n.TargetUserId, _ana));

        async Task<List<Guid>> Bell(Guid who, string[]? events, string[] without) =>
            [.. (await Center(who).GetBellAsync(50, events, without: without)).Alerts.Select(a => a.Id).Where(id => id == sent || id == ready)];

        Assert.Empty(await Bell(_luis, null, [TableAlerts.OrderSent]));
        Assert.Equal([sent], await Bell(_luis, null, []));
        Assert.Equal([ready], await Bell(_ana, null, [TableAlerts.OrderSent]));
        Assert.Equal([ready], await Bell(_ana, [TableAlerts.OrderReady], []));
        Assert.Empty(await Bell(_luis, [TableAlerts.OrderReady], []));
        Assert.Contains((await Center(_luis).GetAlertsAsync()), a => a.Id == ready && a.Destination == $"/restaurant/service?mesa={_related:D}");
    }

    private async Task<List<Guid>> RaisedAsync()
    {
        await using var db = database.CreateContext();
        return await db.Notifications.IgnoreQueryFilters()
            .Where(n => n.RelatedEntityId == _related && n.Channel == NotifyChannel.InApp).Select(n => n.Id).ToListAsync();
    }

    private async Task<bool> IsReadAsync(Guid user, Guid alert) =>
        (await Center(user).GetBellAsync(50, [LostItem])).Alerts.Single(a => a.Id == alert).IsRead;

    private async Task<Guid> AddAsync(string eventKey, DateTime at)
    {
        await using var db = database.CreateContext();
        var row = new E.Notification
        {
            Id = Guid.NewGuid(), PropertyId = SeedIds.Property, Channel = NotifyChannel.InApp, Status = NotifyStatus.Sent, EventType = eventKey,
            Recipient = NotificationCenterService.PanelRecipient, Title = "Aviso de prueba", MessageBody = "Prueba", RelatedEntityId = _related, CreatedAtUtc = at
        };
        db.Notifications.Add(row);
        await db.SaveChangesAsync();
        return row.Id;
    }

    private NotificationCenterService Center(Guid? user) =>
        new(new SqlContextFactory(database), new Tenant(), new EphemeralDataProtectionProvider(),
            new WebhookSender(new NoNetwork(), NullLogger<WebhookSender>.Instance), AuraStay.Tests.Support.TestGuard.Allow, NullLogger<NotificationCenterService>.Instance,
            StaffMailFixture.Mailer(database), StaffMailFixture.Session(user));

    private static E.User Person(Guid id, DateTime since) => new()
    {
        Id = id, PropertyId = SeedIds.Property, FullName = "Persona de prueba", UserName = $"{id:N}@reads.test", NormalizedUserName = $"{id:N}@READS.TEST".ToUpperInvariant(),
        Email = $"{id:N}@reads.test", NormalizedEmail = $"{id:N}@READS.TEST".ToUpperInvariant(), Role = UserRole.Staff, IsActive = true,
        SecurityStamp = Guid.NewGuid().ToString("N"), CreatedAtUtc = since
    };

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }

    private sealed class NoNetwork : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Refuse());

        private sealed class Refuse : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
