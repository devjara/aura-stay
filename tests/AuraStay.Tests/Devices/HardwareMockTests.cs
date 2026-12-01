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
        Assert.Contains(tags, x => x.Code == "TAG-060" && x.Uid is null && x.Status == ReusableTagStatus.Available);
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

    [Theory]
    [InlineData(7, 29, 19, 7)]
    [InlineData(25, 33, 34, 10)]
    [InlineData(45, 37, 55, 15)]
    [InlineData(65, 41, 80, 20)]
    [InlineData(95, 45, 108, 26)]
    public void Qr_versions_preserve_payload_and_valid_error_correction(int length, int expectedSize, int dataLength, int eccLength)
    {
        var payload = new string('A', length);
        var qr = HardwareQr.Encode(payload);
        Assert.Equal(expectedSize, qr.Size);
        var side = qr.Size - 8;
        var cells = qr.Cells.ToHashSet();
        Assert.All(cells, cell => { Assert.InRange(cell.X, 4, side + 3); Assert.InRange(cell.Y, 4, side + 3); });
        bool Reserved(int x, int y) => x == 6 || y == 6 || x <= 8 && y <= 8 || x >= side - 8 && y <= 8 || x <= 8 && y >= side - 8 || side > 21 && Math.Abs(x - (side - 7)) <= 2 && Math.Abs(y - (side - 7)) <= 2;
        var bits = new List<int>();
        var upward = true;
        for (var right = side - 1; right > 0; right -= 2)
        {
            if (right == 6) right--;
            for (var row = 0; row < side; row++) for (var col = 0; col < 2; col++)
            {
                var x = right - col; var y = upward ? side - 1 - row : row;
                if (!Reserved(x, y)) bits.Add(cells.Contains((x + 4, y + 4)) ^ ((x + y) % 2 == 0) ? 1 : 0);
            }
            upward = !upward;
        }
        int Read(int start, int count) => bits.Skip(start).Take(count).Aggregate(0, (value, bit) => value * 2 + bit);
        Assert.Equal(4, Read(0, 4));
        Assert.Equal(length, Read(4, 8));
        Assert.Equal(payload, Encoding.UTF8.GetString(Enumerable.Range(0, length).Select(i => (byte)Read(12 + i * 8, 8)).ToArray()));
        var words = Enumerable.Range(0, dataLength + eccLength).Select(i => Read(i * 8, 8)).ToArray();
        // La evaluación independiente en las raíces del campo debe anular todos los síndromes.
        var exponents = new int[510]; var logarithms = new int[256]; var element = 1;
        for (var i = 0; i < 255; i++) { exponents[i] = exponents[i + 255] = element; logarithms[element] = i; element <<= 1; if (element >= 256) element ^= 0x11d; }
        for (var root = 0; root < eccLength; root++) { var syndrome = 0; foreach (var word in words) syndrome = (syndrome == 0 ? 0 : exponents[logarithms[syndrome] + root]) ^ word; Assert.Equal(0, syndrome); }
    }

    [Fact]
    public void Svg_is_standalone_monochrome_and_preserves_encoded_destination()
    {
        var item = new HardwareExport("PLC-SUIT-01", "https://aurastay.example/guest/suite-aura");
        var svg = XDocument.Parse(HardwareQr.Svg(item, false));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Equal(ns + "svg", svg.Root!.Name);
        Assert.NotEmpty(svg.Descendants(ns + "path"));
        Assert.DoesNotContain(svg.Descendants(), x => x.Name.LocalName is "script" or "image");
        Assert.Equal("PLC-SUIT-01", svg.Descendants(ns + "text").Last().Value);
        Assert.Throws<ArgumentException>(() => HardwareQr.Encode(new string('A', 107)));
    }
}
