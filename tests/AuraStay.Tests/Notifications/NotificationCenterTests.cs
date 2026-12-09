using AuraStay.Tests.Support.Fixtures;
using System.Text.Json;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Xunit;

namespace AuraStay.Tests.Notifications;

public sealed class NotificationCenterTests
{
    [Fact]
    public async Task Seed_covers_modules_rules_and_retryable_delivery()
    {
        var store = new NotificationCenterMockService();
        var kpis = await store.GetKpisAsync();
        Assert.Equal(5, kpis.Unread);
        Assert.Equal(13, kpis.ActiveRules);
        Assert.Equal(16, kpis.TotalRules);
        Assert.Equal(2, kpis.HealthyEndpoints);
        Assert.Equal(11, kpis.SuccessfulDeliveries);
        Assert.Equal(1, kpis.FailedDeliveries);
        var alerts = await store.GetAlertsAsync();
        Assert.All(NotificationDisplay.Modules, module => Assert.Contains(alerts, x => x.Module == module));
        Assert.Contains(alerts, x => x.Priority == AlertPriority.Critical);
        var endpoints = await store.GetEndpointsAsync();
        Assert.All(await store.GetDeliveriesAsync(), delivery => Assert.Contains(endpoints, x => x.Id == delivery.EndpointId && x.Events.Contains(delivery.Event)));
    }

    [Fact]
    public async Task Reading_and_unreading_recalculates_badges()
    {
        var store = new NotificationCenterMockService();
        var alert = (await store.GetAlertsAsync()).First(x => !x.IsRead);
        await store.SetReadAsync(alert.Id, true);
        Assert.Equal(4, (await store.GetKpisAsync()).Unread);
        await store.MarkAllReadAsync();
        Assert.Equal(0, (await store.GetKpisAsync()).Unread);
        await store.SetReadAsync(alert.Id, false);
        Assert.Equal(1, (await store.GetKpisAsync()).Unread);
    }

    [Fact]
    public async Task Rule_tests_respect_channel_switches_and_endpoint_subscriptions()
    {
        var store = new NotificationCenterMockService();
        Assert.Equal(2, await store.TestRuleAsync("ops.lost_item_found"));
        Assert.Equal(6, (await store.GetKpisAsync()).Unread);
        Assert.Equal(14, (await store.GetDeliveriesAsync()).Count);
        foreach (var channel in Enum.GetValues<NotificationChannel>()) await store.SetRuleChannelAsync(new("ops.lost_item_found", channel, false));
        Assert.Equal(12, (await store.GetKpisAsync()).ActiveRules);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestRuleAsync("ops.lost_item_found"));
        await store.SetRuleChannelAsync(new("ops.lost_item_found", NotificationChannel.Panel, true));
        Assert.Equal(0, await store.TestRuleAsync("ops.lost_item_found"));
        Assert.Equal(7, (await store.GetKpisAsync()).Unread);
        Assert.Equal(14, (await store.GetDeliveriesAsync()).Count);
    }

    [Fact]
    public async Task Retry_updates_success_kpi_and_preserves_previous_status()
    {
        var store = new NotificationCenterMockService();
        var failure = (await store.GetDeliveriesAsync()).Single(x => x.HttpStatus == 500);
        await store.SetEndpointActiveAsync(failure.EndpointId, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RetryAsync(failure.Id));
        await store.SetEndpointActiveAsync(failure.EndpointId, true);
        await store.RetryAsync(failure.Id);
        Assert.Equal(500, failure.PreviousHttpStatus);
        Assert.Equal(200, failure.HttpStatus);
        Assert.Equal(2, failure.Attempts);
        Assert.NotNull(failure.RetriedAtUtc);
        Assert.Equal(0, (await store.GetKpisAsync()).FailedDeliveries);
        Assert.Equal(12, (await store.GetKpisAsync()).SuccessfulDeliveries);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RetryAsync(failure.Id));
    }

    [Fact]
    public async Task Editing_is_isolated_and_deleting_keeps_delivery_audit()
    {
        var store = new NotificationCenterMockService();
        var endpoint = (await store.GetEndpointsAsync()).First();
        var draft = endpoint.Copy();
        draft.Events.Clear();
        Assert.NotEmpty(endpoint.Events);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveEndpointAsync(draft));
        var count = (await store.GetDeliveriesAsync()).Count;
        await store.DeleteEndpointAsync(endpoint.Id);
        Assert.Single(await store.GetEndpointsAsync());
        Assert.Equal(count, (await store.GetDeliveriesAsync()).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestEndpointAsync(endpoint.Id));
    }

    [Theory]
    [InlineData("http://n8n.example/webhook/test")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:password@n8n.example/test")]
    [InlineData("no-es-una-url")]
    public async Task Invalid_or_insecure_endpoint_urls_are_rejected(string url)
    {
        var store = new NotificationCenterMockService();
        var draft = new WebhookEndpointCard { Name = "Prueba", Url = url, Secret = NotificationCenterMockService.GenerateSecret(), Events = ["booking.confirmed"] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ProbeDraftAsync(draft));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveEndpointAsync(draft));
        Assert.Equal(2, (await store.GetEndpointsAsync()).Count);
    }

    [Fact]
    public async Task New_endpoint_probes_are_local_and_tests_append_valid_json()
    {
        var store = new NotificationCenterMockService();
        var draft = new WebhookEndpointCard { Name = "Limpieza", Url = "https://n8n.example/webhook/cleaning", Secret = NotificationCenterMockService.GenerateSecret(), Events = ["ops.unit_ready"] };
        Assert.Equal(64, draft.Secret.Length);
        Assert.Equal(200, (await store.ProbeDraftAsync(draft)).HttpStatus);
        Assert.Equal(2, (await store.GetEndpointsAsync()).Count);
        await store.SaveEndpointAsync(draft);
        await store.TestEndpointAsync(draft.Id);
        var delivery = (await store.GetDeliveriesAsync()).First();
        Assert.Equal(draft.Id, delivery.EndpointId);
        using var payload = JsonDocument.Parse(delivery.Payload);
        Assert.Equal("ops.unit_ready", payload.RootElement.GetProperty("event").GetString());
        Assert.True(Guid.TryParse(payload.RootElement.GetProperty("propertyId").GetString(), out _));
        Assert.Equal(DateTimeKind.Utc, payload.RootElement.GetProperty("timestampUtc").GetDateTime().Kind);
        Assert.Equal("Habitación 204", payload.RootElement.GetProperty("data").GetProperty("unit").GetString());
        Assert.Equal(3, (await store.GetKpisAsync()).HealthyEndpoints);
    }
}
