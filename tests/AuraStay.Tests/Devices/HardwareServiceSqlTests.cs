using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Devices.Registry.Models;
using AuraStay.Web.Features.Devices.Registry.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Devices;

/// <summary>Dispositivos contra SQL Server. Cada prueba deshace lo que escribe y ninguna sale a la red.</summary>
[Collection(SqlCollection.Name)]
public sealed class HardwareServiceSqlTests(SqlTestDatabase database)
{
    [Fact]
    public async Task Codes_and_chip_ids_are_unique_in_the_inventory()
    {
        var tags = await Service().GetTagsAsync();

        Assert.NotEmpty(tags);
        Assert.Equal(tags.Count, tags.Select(x => x.Code).Distinct().Count());
        var uids = tags.Where(x => x.Uid is not null).Select(x => x.Uid).ToList();
        Assert.Equal(uids.Count, uids.Distinct().Count());
    }

    /// <summary>De un equipo USB responde quien está en el mostrador; el uso del día solo sube si contestó.</summary>
    [Fact]
    public async Task Testing_a_usb_device_records_the_answer_and_its_use()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var offline = (await store.GetPeripheralsAsync()).First(x => !x.Connected && x.Connection == PeripheralConnection.Usb);
        var before = await store.GetKpisAsync();

        Assert.True((await store.TestPeripheralAsync(offline.Id)).Connected);
        var tested = await PeripheralAsync(store, offline.Id);
        Assert.True(tested.Connected);
        Assert.NotNull(tested.LastHeartbeatAtUtc);
        Assert.Equal(1, tested.UsageToday);
        Assert.Equal(before.Connected + 1, (await store.GetKpisAsync()).Connected);

        Assert.False((await store.TestPeripheralAsync(offline.Id, reportedFailure: true)).Connected);
        Assert.Equal(1, (await PeripheralAsync(store, offline.Id)).UsageToday);
        Assert.Equal(before.Incidents, (await store.GetKpisAsync()).Incidents);

        await store.SetPeripheralActiveAsync(offline.Id, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TestPeripheralAsync(offline.Id));
        Assert.Equal("En pausa", (await PeripheralAsync(store, offline.Id)).StatusLabel);
    }

    /// <summary>Con otra dirección, la última prueba ya no vale.</summary>
    [Fact]
    public async Task Changing_the_address_is_validated_and_forgets_the_last_test()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var printer = (await store.GetPeripheralsAsync()).First(x => x.Connection == PeripheralConnection.Network);
        Assert.True(printer.Connected);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePeripheralAsync(printer with { IpAddress = "999.0.0.1" }));
        Assert.Equal(printer.IpAddress, (await PeripheralAsync(store, printer.Id)).IpAddress);

        await store.SavePeripheralAsync(printer with { IpAddress = "192.168.1.92" });
        var saved = await PeripheralAsync(store, printer.Id);
        Assert.Equal("192.168.1.92", saved.IpAddress);
        Assert.False(saved.Connected);
    }

    [Fact]
    public async Task Batch_creation_is_atomic_and_never_invents_physical_uids()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = await store.GetKpisAsync();
        var batch = new TagBatchRequest("LOTE-", 41, 20, ReusableTagKind.Luggage, "PLA / 3D");

        Assert.Equal(20, await store.CreateTagBatchAsync(batch));
        Assert.Contains(await store.GetTagsAsync(), x => x.Code == "LOTE-60" && x.Uid is null && x.Status == ReusableTagStatus.Available);
        Assert.Equal(before.Available + 20, (await store.GetKpisAsync()).Available);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateTagBatchAsync(batch with { Start = 30 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateTagBatchAsync(batch with { Quantity = 201 }));
        Assert.Equal(before.Tags + 20, (await store.GetKpisAsync()).Tags);
    }

    [Fact]
    public async Task Tags_reject_duplicate_codes_uids_and_malformed_chip_ids()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var first = (await store.GetTagsAsync()).First(x => x.Uid is not null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = first.Code }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = "TAG-941", Uid = first.Uid }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveTagAsync(new() { Code = "TAG-941", Uid = "ZZ:XX:00:11" }));

        await store.SaveTagAsync(new() { Code = "tag-941", Uid = "04:de:ad:be:ef:00:01" });
        Assert.Contains(await store.GetTagsAsync(), x => x.Code == "TAG-941" && x.Uid == "04:DE:AD:BE:EF:00:01");
    }

    /// <summary>Un tag en uso solo se libera al entregar su folio; uno libre cambia de estado y mueve las cifras.</summary>
    [Fact]
    public async Task A_tag_in_use_is_locked_and_a_free_one_recalculates_the_inventory()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var tags = await store.GetTagsAsync();
        var used = tags.First(x => x.Status == ReusableTagStatus.InUse);
        var free = tags.First(x => x.Status == ReusableTagStatus.Available);
        var before = await store.GetKpisAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ChangeTagStatusAsync(used.Id, ReusableTagStatus.Damaged));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReleaseTagAsync(used.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReleaseTagAsync(free.Id));

        await store.ChangeTagStatusAsync(free.Id, ReusableTagStatus.Damaged);
        var damaged = await store.GetKpisAsync();
        Assert.Equal(before.Available - 1, damaged.Available);
        Assert.Equal(before.Incidents + 1, damaged.Incidents);

        await store.ChangeTagStatusAsync(free.Id, ReusableTagStatus.Retired);
        var retired = await store.GetKpisAsync();
        Assert.Equal(before.Tags - 1, retired.Tags);
        Assert.Equal(before.Incidents, retired.Incidents);
    }

    [Fact]
    public async Task Plates_support_save_toggle_delete_and_reject_unsafe_targets()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = (await store.GetKpisAsync()).InstalledPlates;
        var plate = new FixedPlateRow { Code = "PLC-LOFT-95", Location = "Loft Marea", Target = "javascript:alert(1)" };

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePlateAsync(plate));
        plate.Target = "/guest/loft-marea";
        await store.SavePlateAsync(plate);
        Assert.Equal(before + 1, (await store.GetKpisAsync()).InstalledPlates);
        await store.SetPlateActiveAsync(plate.Id, false);
        Assert.Equal(before, (await store.GetKpisAsync()).InstalledPlates);
        await store.DeletePlateAsync(plate.Id);
        Assert.DoesNotContain(await store.GetPlatesAsync(), x => x.Id == plate.Id);
    }

    [Theory]
    [InlineData("//evil.example/path", false)]
    [InlineData("https://user:password@example.com/path", false)]
    [InlineData("https://example.com/guest", true)]
    public void Only_safe_targets_are_accepted(string target, bool safe) => Assert.Equal(safe, HardwareRules.IsSafeTarget(target));

    /// <summary>
    /// Las placas apuntan a rutas que existen: el portal del huésped y la carta pública.
    /// </summary>
    [Fact]
    public async Task Plates_point_to_routes_that_exist()
    {
        var plates = await Service().GetPlatesAsync();

        Assert.NotEmpty(plates);
        Assert.All(plates, plate => Assert.Matches(@"^/(guest/[a-z0-9-]+|menu/[0-9a-f-]{36})$", plate.Target));
    }

    private static async Task<PeripheralCard> PeripheralAsync(HardwareService store, Guid id) =>
        (await store.GetPeripheralsAsync()).Single(x => x.Id == id);

    private HardwareService Service() =>
        new(new SqlContextFactory(database), new Tenant(), TestGuard.Allow, NullLogger<HardwareService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
