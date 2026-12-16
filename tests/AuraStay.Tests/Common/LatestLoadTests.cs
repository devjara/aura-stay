using AuraStay.Web.Common.Ui;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// Dos cargas de la misma pantalla que terminan al revés de como se pidieron: gana la última que se pidió, no la última que llegó.
/// </summary>
public class LatestLoadTests
{
    /// <summary>
    /// El filtro viejo tarda más y llega después: no pisa al nuevo.
    /// </summary>
    [Fact]
    public async Task A_slow_old_load_does_not_overwrite_a_newer_one()
    {
        var load = new LatestLoad();
        var slow = new TaskCompletionSource<string>();
        var shown = "";

        var old = load.RunAsync(() => slow.Task, v => shown = v);
        var applied = await load.RunAsync(() => Task.FromResult("nuevo"), v => shown = v);

        slow.SetResult("viejo");

        Assert.True(applied);
        Assert.False(await old);
        Assert.Equal("nuevo", shown);
    }

    /// <summary>
    /// Una sola carga se pinta.
    /// </summary>
    [Fact]
    public async Task A_lone_load_is_applied()
    {
        var load = new LatestLoad();
        var shown = 0;

        Assert.True(await load.RunAsync(() => Task.FromResult(7), v => shown = v));
        Assert.Equal(7, shown);
    }

    /// <summary>
    /// El error de una carga que ya nadie espera se descarta; el de la última sí llega.
    /// </summary>
    [Fact]
    public async Task Only_the_latest_load_reports_its_error()
    {
        var load = new LatestLoad();
        var failing = new TaskCompletionSource<int>();

        var old = load.RunAsync(() => failing.Task, _ => { });
        await load.RunAsync(() => Task.FromResult(1), _ => { });
        failing.SetException(new InvalidOperationException("viejo"));

        Assert.False(await old);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            load.RunAsync<int>(() => throw new InvalidOperationException("último"), _ => { }));
    }

    /// <summary>
    /// En una carga de varios pasos, el ticket deja de valer en cuanto se pide otra.
    /// </summary>
    [Fact]
    public async Task A_ticket_stops_being_current_when_another_load_starts()
    {
        var load = new LatestLoad();
        var gate = new TaskCompletionSource();
        var sawCurrent = true;

        var first = load.RunAsync(async ticket =>
        {
            await gate.Task;
            sawCurrent = ticket.IsCurrent;
        });

        await load.RunAsync(_ => Task.CompletedTask);
        gate.SetResult();
        await first;

        Assert.False(sawCurrent);
    }
}
