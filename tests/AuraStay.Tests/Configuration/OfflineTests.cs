using AuraStay.Web.Features.Configuration.Offline.Models;
using AuraStay.Web.Features.Configuration.Offline.Services;
using Xunit;

namespace AuraStay.Tests.Configuration;

public sealed class OfflineTests
{
    [Fact]
    public async Task An_outage_enqueues_two_events_once_and_keeps_local_storage()
    {
        var service = new OfflineMockService();
        var before = await service.GetSnapshotAsync();
        await service.SetInternetAsync(false);
        await service.SetInternetAsync(false);
        var after = await service.GetSnapshotAsync();
        Assert.Equal(before.Events.Count + 2, after.Events.Count);
        Assert.Equal(before.UsedGb, after.UsedGb);
        Assert.False(after.CanSend);
        Assert.Equal(2, after.Events.Skip(before.Events.Count).Count(x => x.State == OutboundState.Waiting));
    }

    [Fact]
    public async Task Retrying_offline_preserves_attempts_and_payload()
    {
        var service = new OfflineMockService();
        var item = (await service.GetSnapshotAsync()).Events.First(x => x.State == OutboundState.Error);
        await service.SetInternetAsync(false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RetryAsync(item.Id));
        var after = (await service.GetSnapshotAsync()).Events.Single(x => x.Id == item.Id);
        Assert.Equal(item.Attempts, after.Attempts);
        Assert.Equal(item.Payload, after.Payload);
    }

    [Fact]
    public async Task Concurrent_retries_send_an_event_only_once()
    {
        var service = new OfflineMockService();
        var item = (await service.GetSnapshotAsync()).Events.First(x => x.State == OutboundState.Error);
        var results = await Task.WhenAll(service.RetryAsync(item.Id), service.RetryAsync(item.Id));
        Assert.Single(results, x => x);
        var after = (await service.GetSnapshotAsync()).Events.Single(x => x.Id == item.Id);
        Assert.Equal(item.Attempts + 1, after.Attempts);
        Assert.Equal(OutboundState.Synced, after.State);
    }

    [Fact]
    public async Task A_cut_during_delivery_leaves_the_event_waiting()
    {
        var service = new OfflineMockService();
        var item = (await service.GetSnapshotAsync()).Events.First(x => x.State == OutboundState.Waiting);
        var delivery = service.RetryAsync(item.Id);
        await service.SetInternetAsync(false);
        Assert.False(await delivery);
        var after = (await service.GetSnapshotAsync()).Events.Single(x => x.Id == item.Id);
        Assert.Equal(0, after.Attempts);
        Assert.Equal(OutboundState.Waiting, after.State);
    }

    [Fact]
    public async Task Closed_mode_blocks_external_events_and_cloud_replication()
    {
        var service = new OfflineMockService();
        await service.SaveConfigurationAsync(new() { Mode = OperationMode.Closed });
        var before = await service.GetSnapshotAsync();
        await service.SetInternetAsync(false);
        await service.CreateBackupAsync();
        var after = await service.GetSnapshotAsync();
        Assert.Equal(before.Events.Count, after.Events.Count);
        Assert.Equal(before.Backups.Count + 1, after.Backups.Count);
        Assert.False(after.CanSend);
    }

    [Fact]
    public async Task Hybrid_backup_works_offline_and_queues_an_outbound_replica()
    {
        var service = new OfflineMockService();
        await service.SetInternetAsync(false);
        var backup = await service.CreateBackupAsync();
        var snapshot = await service.GetSnapshotAsync();
        Assert.Contains(snapshot.Backups, x => x.Id == backup.Id);
        Assert.Contains(snapshot.Events, x => x.Kind == OutboundKind.Replication && x.State == OutboundState.Waiting);
        Assert.Equal(226.6m, snapshot.UsedGb);
    }

    [Fact]
    public async Task Cloud_mode_cannot_back_up_an_unreachable_database()
    {
        var service = new OfflineMockService();
        await service.SaveConfigurationAsync(new() { Mode = OperationMode.Cloud });
        await service.SetInternetAsync(false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateBackupAsync());
    }

    [Theory]
    [InlineData("192.168.1.10", true)]
    [InlineData("10.0.0.10", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("192.168.1.999", false)]
    [InlineData("127.0.0.1", false)]
    public void Only_requested_private_ranges_are_accepted(string ip, bool valid) =>
        Assert.Equal(valid, OfflineMockService.Validate(new() { ServerIp = ip }) is null);

    [Theory]
    [InlineData("http://aura.local", true)]
    [InlineData("https://hotel.local", true)]
    [InlineData("http://192.168.1.10", false)]
    [InlineData("http://aura.local/admin", false)]
    [InlineData("http://aura.local?admin=1", false)]
    [InlineData("https://external.example", false)]
    public void Plate_domains_cannot_embed_an_ip_or_an_admin_route(string domain, bool valid) =>
        Assert.Equal(valid, OfflineMockService.Validate(new() { LocalDomain = domain }) is null);

    [Fact]
    public async Task Unsaved_drafts_and_snapshot_edits_do_not_change_the_store()
    {
        var service = new OfflineMockService();
        var snapshot = await service.GetSnapshotAsync();
        snapshot.Configuration.Mode = OperationMode.Closed;
        snapshot.Events[0].State = OutboundState.Error;
        Assert.True((await service.GetSnapshotAsync()).CanSend);
        Assert.Equal(OutboundState.Synced, (await service.GetSnapshotAsync()).Events[0].State);
    }
}
