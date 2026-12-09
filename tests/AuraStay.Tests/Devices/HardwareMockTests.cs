using AuraStay.Tests.Support.Fixtures;
using System.Text;
using System.Xml.Linq;
using AuraStay.Web.Features.Devices.Registry.Models;
using AuraStay.Web.Features.Devices.Registry.Services;
using Xunit;

namespace AuraStay.Tests.Devices;

public sealed class HardwareMockTests
{
    [Fact]
    public async Task Seed_contains_four_peripherals_forty_tags_and_eight_plates()
    {
        var store = new HardwareMockService();
        var kpis = await store.GetKpisAsync();
        Assert.Equal(new HardwareKpis(3, 4, 40, 14, 23, 8, 4), kpis);
        var tags = await store.GetTagsAsync();
        Assert.Equal(40, tags.Select(x => x.Code).Distinct().Count());
        Assert.Equal(40, tags.Select(x => x.Uid).Distinct().Count());
        Assert.Contains(tags, x => x.Kind == ReusableTagKind.Wristband && x.Status == ReusableTagStatus.InUse);
        Assert.Contains(await store.GetPlatesAsync(), x => x.Destination == PlateDestination.CommonArea);
    }

    [Fact]
    public async Task Peripheral_tests_reconnect_increment_usage_and_can_simulate_failure()
    {
        var store = new HardwareMockService();
        var offline = (await store.GetPeripheralsAsync()).Single(x => !x.Connected);
        var usage = offline.UsageToday;
        Assert.True((await store.TestPeripheralAsync(offline.Id)).Connected);
        Assert.Equal(4, (await store.GetKpisAsync()).Connected);
        Assert.Equal(usage + 1, offline.UsageToday);
        Assert.NotNull(offline.LastHeartbeatAtUtc);
        Assert.False((await store.TestPeripheralAsync(offline.Id, true)).Connected);
        Assert.Equal(4, (await store.GetKpisAsync()).Incidents);
        await store.SetPeripheralActiveAsync(offline.Id, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestPeripheralAsync(offline.Id));
        Assert.Equal("En pausa", offline.StatusLabel);
    }

    [Fact]
    public async Task Network_configuration_is_validated_and_edits_do_not_mutate_original()
    {
        var store = new HardwareMockService();
        var printer = (await store.GetPeripheralsAsync()).First(x => x.Connection == PeripheralConnection.Network);
        var draft = printer with { IpAddress = "999.0.0.1" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePeripheralAsync(draft));
        Assert.Equal("192.168.1.81", printer.IpAddress);
        draft.IpAddress = "192.168.1.92";
        await store.SavePeripheralAsync(draft);
        Assert.False((await store.GetPeripheralsAsync()).Single(x => x.Id == draft.Id).Connected);
        Assert.True((await store.ProbePeripheralDraftAsync(draft, false)).Connected);
        await store.SavePeripheralAsync(draft);
        Assert.True((await store.GetPeripheralsAsync()).Single(x => x.Id == draft.Id).Connected);
        Assert.False((await store.ProbePeripheralDraftAsync(draft, true)).Connected);
    }

    [Fact]
    public async Task Batch_creation_is_atomic_and_never_invents_physical_uids()
    {
        var store = new HardwareMockService();
        var batch = new TagBatchRequest("TAG-", 41, 20, ReusableTagKind.Luggage, "PLA / 3D");
        Assert.Equal(20, await store.CreateTagBatchAsync(batch));
        var tags = await store.GetTagsAsync();
        Assert.Equal(60, tags.Count);
        Assert.Contains(tags, x => x.Code == "TAG-60" && x.Uid is null && x.Status == ReusableTagStatus.Available);
        Assert.Equal(43, (await store.GetKpisAsync()).Available);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateTagBatchAsync(batch with { Start = 30 }));
        Assert.Equal(60, (await store.GetTagsAsync()).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateTagBatchAsync(batch with { Quantity = 201 }));
    }

    [Fact]
    public async Task Tags_reject_duplicate_codes_uids_and_malformed_chip_ids()
    {
        var store = new HardwareMockService();
        var first = (await store.GetTagsAsync()).First();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = first.Code }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = "TAG-041", Uid = first.Uid }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = "TAG-041", Uid = "ZZ:XX:00:11" }));
        var uid = await store.SimulateUidAsync();
        await store.SaveTagAsync(new() { Code = "tag-041", Uid = uid.ToLowerInvariant() });
        Assert.Contains(await store.GetTagsAsync(), x => x.Code == "TAG-041" && x.Uid == uid);
    }

    [Fact]
    public async Task Release_clears_assignment_and_status_changes_recalculate_inventory()
    {
        var store = new HardwareMockService();
        var tag = (await store.GetTagsAsync()).First(x => x.Status == ReusableTagStatus.InUse);
        var cycles = tag.UseCycles;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ChangeTagStatusAsync(tag.Id, ReusableTagStatus.Damaged));
        await store.ReleaseTagAsync(tag.Id);
        Assert.Null(tag.AssignmentCode);
        Assert.Null(tag.GuestName);
        Assert.Equal(cycles + 1, tag.UseCycles);
        Assert.Equal(24, (await store.GetKpisAsync()).Available);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReleaseTagAsync(tag.Id));
        await store.ChangeTagStatusAsync(tag.Id, ReusableTagStatus.Damaged);
        Assert.Equal(5, (await store.GetKpisAsync()).Incidents);
        await store.ChangeTagStatusAsync(tag.Id, ReusableTagStatus.Retired);
        Assert.Equal(39, (await store.GetKpisAsync()).Tags);
        Assert.Equal(4, (await store.GetKpisAsync()).Incidents);
    }

    [Fact]
    public async Task Plates_support_save_toggle_delete_and_reject_unsafe_targets()
    {
        var store = new HardwareMockService();
        var plate = new FixedPlateRow { Code = "PLC-LOFT-05", Location = "Loft Marea", Target = "javascript:alert(1)" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePlateAsync(plate));
        plate.Target = "/guest/loft-marea";
        await store.SavePlateAsync(plate);
        Assert.Equal(9, (await store.GetKpisAsync()).InstalledPlates);
        await store.SetPlateActiveAsync(plate.Id, false);
        Assert.Equal(8, (await store.GetKpisAsync()).InstalledPlates);
        await store.DeletePlateAsync(plate.Id);
        Assert.Equal(8, (await store.GetPlatesAsync()).Count);
        Assert.False(HardwareMockService.IsSafeTarget("//evil.example/path"));
        Assert.False(HardwareMockService.IsSafeTarget("https://user:password@example.com/path"));
        Assert.True(HardwareMockService.IsSafeTarget("https://example.com/guest"));
    }

    /// <summary>
    /// Las placas del inventario de muestra apuntan a rutas que existen: el
    /// portal del huésped y la carta pública. Antes la carta iba a /r/...,
    /// que nunca existió, y la placa impresa no llevaba a ningún sitio.
    /// </summary>
    [Fact]
    public async Task Sample_plates_point_to_routes_that_exist()
    {
        var plates = await new HardwareMockService().GetPlatesAsync();

        Assert.All(plates, plate => Assert.Matches(@"^/(guest/[a-z0-9-]+|menu/[0-9a-f-]{36})$", plate.Target));
        Assert.DoesNotContain(plates, plate => plate.Target.StartsWith("/r/", StringComparison.Ordinal));
    }
}
