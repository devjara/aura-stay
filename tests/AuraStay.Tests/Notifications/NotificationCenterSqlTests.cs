using System.Net;
using System.Text.Json;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Notifications;

/// <summary>El centro de notificaciones contra SQL Server. Cada prueba deshace lo que escribe; los webhooks los contesta un receptor local.</summary>
[Collection(SqlCollection.Name)]
public sealed class NotificationCenterSqlTests(SqlTestDatabase database)
{
    private const string LostItem = "ops.lost_item_found";
    private readonly Receiver _receiver = new();

    [Fact]
    public async Task Every_event_of_the_catalog_has_its_rule()
    {
        var store = Service();

        Assert.Equal(NotificationCatalog.Events.Select(e => e.Key), (await store.GetRulesAsync()).Select(r => r.Key));
        Assert.Equal(NotificationCatalog.Events.Count, (await store.GetKpisAsync()).TotalRules);
    }

    [Fact]
    public async Task Reading_and_unreading_recalculates_badges()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = (await store.GetKpisAsync()).Unread;

        await store.TestRuleAsync(LostItem);
        Assert.Equal(before + 1, (await store.GetKpisAsync()).Unread);

        var alert = (await store.GetAlertsAsync()).First(x => !x.IsRead);
        await store.SetReadAsync(alert.Id, true);
        Assert.Equal(before, (await store.GetKpisAsync()).Unread);

        await store.MarkAllReadAsync();
        Assert.Equal(0, (await store.GetKpisAsync()).Unread);

        await store.SetReadAsync(alert.Id, false);
        Assert.Equal(1, (await store.GetKpisAsync()).Unread);
    }

    [Fact]
    public async Task Rule_tests_respect_channel_switches_and_endpoint_subscriptions()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        await store.SetRuleChannelAsync(new(LostItem, NotificationChannel.Webhook, true));
        await store.SaveEndpointAsync(Endpoint(LostItem));
        await store.SaveEndpointAsync(Endpoint("ops.unit_ready"));
        var subscribed = (await store.GetEndpointsAsync()).Count(x => x.Active && x.Events.Contains(LostItem));
        var before = await store.GetKpisAsync();
        var sent = (await store.GetDeliveriesAsync()).Count;

        Assert.Equal(subscribed, await store.TestRuleAsync(LostItem));
        Assert.Equal(sent + subscribed, (await store.GetDeliveriesAsync()).Count);

        foreach (var channel in Enum.GetValues<NotificationChannel>()) await store.SetRuleChannelAsync(new(LostItem, channel, false));
        Assert.Equal(before.ActiveRules - 1, (await store.GetKpisAsync()).ActiveRules);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestRuleAsync(LostItem));

        await store.SetRuleChannelAsync(new(LostItem, NotificationChannel.Panel, true));
        Assert.Equal(0, await store.TestRuleAsync(LostItem));
        Assert.Equal(sent + subscribed, (await store.GetDeliveriesAsync()).Count);
    }

    [Fact]
    public async Task Retry_updates_success_kpi_and_preserves_previous_status()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var endpoint = await store.SaveEndpointAsync(Endpoint("ops.unit_ready"));
        _receiver.Status = HttpStatusCode.InternalServerError;
        await store.TestEndpointAsync(endpoint.Id);
        var failure = (await store.GetDeliveriesAsync()).Single(x => x.EndpointId == endpoint.Id);
        Assert.Equal(500, failure.HttpStatus);
        var before = await store.GetKpisAsync();

        await store.SetEndpointActiveAsync(endpoint.Id, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RetryAsync(failure.Id));
        await store.SetEndpointActiveAsync(endpoint.Id, true);
        _receiver.Status = HttpStatusCode.OK;
        await store.RetryAsync(failure.Id);

        var retried = (await store.GetDeliveriesAsync()).Single(x => x.Id == failure.Id);
        Assert.Equal(500, retried.PreviousHttpStatus);
        Assert.Equal(200, retried.HttpStatus);
        Assert.Equal(2, retried.Attempts);
        Assert.NotNull(retried.RetriedAtUtc);
        Assert.Equal(before.FailedDeliveries - 1, (await store.GetKpisAsync()).FailedDeliveries);
        Assert.Equal(before.SuccessfulDeliveries + 1, (await store.GetKpisAsync()).SuccessfulDeliveries);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RetryAsync(failure.Id));
    }

    [Fact]
    public async Task Deleting_an_endpoint_keeps_its_delivery_history()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var endpoint = await store.SaveEndpointAsync(Endpoint("ops.unit_ready"));
        await store.TestEndpointAsync(endpoint.Id);
        var count = (await store.GetDeliveriesAsync()).Count;

        var draft = endpoint.Copy();
        draft.Events.Clear();
        Assert.NotEmpty(endpoint.Events);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveEndpointAsync(draft));

        await store.DeleteEndpointAsync(endpoint.Id);
        Assert.DoesNotContain(await store.GetEndpointsAsync(), x => x.Id == endpoint.Id);
        Assert.Equal(count, (await store.GetDeliveriesAsync()).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestEndpointAsync(endpoint.Id));
    }

    /// <summary>El interruptor del formulario se guarda, al crear y al editar.</summary>
    [Fact]
    public async Task The_active_switch_is_saved_with_the_form()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var draft = Endpoint("ops.unit_ready");
        draft.Active = false;
        var saved = await store.SaveEndpointAsync(draft);
        Assert.False((await store.GetEndpointsAsync()).Single(x => x.Id == saved.Id).Active);

        saved.Active = true;
        await store.SaveEndpointAsync(saved);
        Assert.True((await store.GetEndpointsAsync()).Single(x => x.Id == saved.Id).Active);
    }

    [Theory]
    [InlineData("http://n8n.example/webhook/test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:password@n8n.example/test")]
    [InlineData("no-es-una-url")]
    public async Task Invalid_or_insecure_endpoint_urls_are_rejected(string url)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var count = (await store.GetEndpointsAsync()).Count;
        var draft = Endpoint("booking.confirmed");
        draft.Url = url;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ProbeDraftAsync(draft));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveEndpointAsync(draft));
        Assert.Equal(count, (await store.GetEndpointsAsync()).Count);
        Assert.Equal(0, _receiver.Requests);
    }

    [Fact]
    public async Task Probing_saves_nothing_and_a_test_sends_a_valid_payload()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var draft = Endpoint("ops.unit_ready");
        var count = (await store.GetEndpointsAsync()).Count;
        Assert.Equal(64, draft.Secret.Length);

        Assert.Equal(200, (await store.ProbeDraftAsync(draft)).HttpStatus);
        Assert.Equal(count, (await store.GetEndpointsAsync()).Count);

        var saved = await store.SaveEndpointAsync(draft);
        await store.TestEndpointAsync(saved.Id);
        var delivery = (await store.GetDeliveriesAsync()).Single(x => x.EndpointId == saved.Id);
        using var payload = JsonDocument.Parse(delivery.Payload);
        Assert.Equal("ops.unit_ready", payload.RootElement.GetProperty("event").GetString());
        Assert.Equal(SeedIds.Property.ToString(), payload.RootElement.GetProperty("propertyId").GetString());
        Assert.Equal(DateTimeKind.Utc, payload.RootElement.GetProperty("timestampUtc").GetDateTime().Kind);
    }

    private static WebhookEndpointCard Endpoint(string key) => new()
    {
        Name = $"Prueba {key}", Url = "https://n8n.example/webhook/test", Secret = NotificationRules.GenerateSecret(), Events = [key]
    };

    private NotificationCenterService Service() =>
        new(new SqlContextFactory(database), new Tenant(), new EphemeralDataProtectionProvider(),
            new WebhookSender(_receiver, NullLogger<WebhookSender>.Instance), TestGuard.Allow, NullLogger<NotificationCenterService>.Instance,
            StaffMailFixture.Mailer(database), StaffMailFixture.Session(SeedIds.Management));

    /// <summary>Contesta los webhooks sin salir a la red.</summary>
    private sealed class Receiver : HttpMessageHandler, IHttpClientFactory
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int Requests { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(Status));
        }
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
