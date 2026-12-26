using AuraStay.Web.Features.Devices.Registry.Models;
using Xunit;

namespace AuraStay.Tests.Devices;

/// <summary>La tarjeta cuenta cuándo respondió el equipo, sin prometer una conexión que nadie vigila.</summary>
public sealed class PeripheralStatusTests
{
    private static readonly DateTime Now = new(2026, 12, 26, 18, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(24 * 24 * 60, "Última prueba correcta: hace 24 días")]
    [InlineData(30 * 60, "Última prueba correcta: hace 1 día")]
    [InlineData(3 * 60, "Última prueba correcta: hace 3 h")]
    [InlineData(5, "Última prueba correcta: hace 5 min")]
    [InlineData(0, "Última prueba correcta: hace 1 seg")]
    public void A_good_test_says_how_long_ago_it_was(int minutesAgo, string expected) =>
        Assert.Equal(expected, new PeripheralCard { Connected = true, LastHeartbeatAtUtc = Now.AddMinutes(-minutesAgo) }.StatusAt(Now));

    [Fact]
    public void A_failed_or_paused_device_does_not_boast_of_an_old_test()
    {
        Assert.Equal("Sin conexión", new PeripheralCard { LastHeartbeatAtUtc = Now }.StatusAt(Now));
        Assert.Equal("En pausa", new PeripheralCard { Active = false, Connected = true, LastHeartbeatAtUtc = Now }.StatusAt(Now));
    }
}
