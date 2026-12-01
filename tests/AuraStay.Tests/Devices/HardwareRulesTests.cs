using System.Net;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Devices.Registry.Models;
using AuraStay.Web.Features.Devices.Registry.Services;
using Xunit;

namespace AuraStay.Tests.Devices;

/// <summary>
/// Las reglas que comparten el mock y <see cref="HardwareService"/>.
/// </summary>
public class HardwareRulesTests
{
    /// <summary>
    /// Con tres dígitos, TAG-041 se ordenaría entre TAG-04 y TAG-05, en medio
    /// de los cuarenta grabados del guardaequipaje.
    /// </summary>
    [Fact]
    public void Batch_codes_use_two_digits_like_the_engraved_tags()
    {
        var (codes, material) = HardwareRules.BatchCodes(new TagBatchRequest("tag-", 41, 3, ReusableTagKind.Luggage, " PLA / 3D "));

        Assert.Equal(["TAG-41", "TAG-42", "TAG-43"], codes);
        Assert.Equal("PLA / 3D", material);
    }

    [Theory]
    [InlineData("1TAG-", 1, 10)]
    [InlineData("TAG-", 0, 10)]
    [InlineData("TAG-", 1, 201)]
    [InlineData("TAG-", 999999, 2)]
    public void Invalid_batches_are_rejected(string prefix, int start, int quantity) =>
        Assert.Throws<InvalidOperationException>(() => HardwareRules.BatchCodes(new TagBatchRequest(prefix, start, quantity, ReusableTagKind.Luggage, "PVC")));

    /// <summary>
    /// «En uso» no se guarda: lo da el folio abierto, y manda sobre el estado físico.
    /// </summary>
    [Fact]
    public void An_open_ticket_makes_a_tag_in_use_whatever_its_condition()
    {
        Assert.Equal(ReusableTagStatus.InUse, HardwareRules.StatusFor(TagCondition.Ok, inUse: true));
        Assert.Equal(ReusableTagStatus.Available, HardwareRules.StatusFor(TagCondition.Ok, inUse: false));
        Assert.Equal(ReusableTagStatus.Damaged, HardwareRules.StatusFor(TagCondition.Damaged, inUse: false));
        Assert.Equal(ReusableTagStatus.Retired, HardwareRules.StatusFor(TagCondition.Retired, inUse: false));
    }

    /// <summary>Asignar un tag se hace desde el mostrador, no a mano desde Dispositivos.</summary>
    [Fact]
    public void In_use_cannot_be_set_by_hand() =>
        Assert.Throws<InvalidOperationException>(() => HardwareRules.ConditionFor(ReusableTagStatus.InUse));

    [Fact]
    public void Tags_are_normalized_and_bad_uids_rejected()
    {
        var tag = HardwareRules.NormalizeTag(new ReusableTagRow { Code = " tag-41 ", Uid = " 04:a2:9f:1c ", Material = "PVC" });

        Assert.Equal("TAG-41", tag.Code);
        Assert.Equal("04:A2:9F:1C", tag.Uid);
        Assert.Throws<InvalidOperationException>(() => HardwareRules.NormalizeTag(tag with { Uid = "ZZ:XX:00:11" }));
        Assert.Throws<InvalidOperationException>(() => HardwareRules.NormalizeTag(tag with { Material = " " }));
    }

    /// <summary>
    /// Lo contrario que en los webhooks: la impresora tiene que estar en la red
    /// del hotel, y solo en un puerto de impresión. Si no, el formulario sería
    /// un escáner de puertos.
    /// </summary>
    [Theory]
    [InlineData("192.168.1.81", 9100, true)]
    [InlineData("10.0.0.5", 631, true)]
    [InlineData("172.20.1.1", 515, true)]
    [InlineData("8.8.8.8", 9100, false)]
    [InlineData("127.0.0.1", 9100, false)]
    [InlineData("172.32.0.1", 9100, false)]
    [InlineData("192.168.1.81", 22, false)]
    [InlineData("192.168.1.81", 1433, false)]
    public void Printer_probes_only_reach_local_printer_ports(string ip, int port, bool allowed)
    {
        if (allowed)
            HardwareRules.ValidatePrinterProbe(ip, port);
        else
            Assert.Throws<InvalidOperationException>(() => HardwareRules.ValidatePrinterProbe(ip, port));
    }

    [Fact]
    public void Ipv6_is_never_private_for_printer_probes() =>
        Assert.False(HardwareRules.IsPrivateIPv4(IPAddress.Parse("fd00::1")));

    [Theory]
    [InlineData("/guest/cabana-coral", true)]
    [InlineData("https://aura.example/carta", true)]
    [InlineData("//evil.example", false)]
    [InlineData("http://aura.example", false)]
    [InlineData("https://user:pass@aura.example", false)]
    [InlineData("/a\\b", false)]
    public void Plate_targets_must_be_local_paths_or_https(string target, bool safe) =>
        Assert.Equal(safe, HardwareRules.IsSafeTarget(target));

    [Fact]
    public void Plate_action_labels_round_trip()
    {
        foreach (var label in HardwareLabels.PlateActions)
            Assert.Equal(label, HardwareRules.Label(HardwareRules.Actions[label]));
    }
}
