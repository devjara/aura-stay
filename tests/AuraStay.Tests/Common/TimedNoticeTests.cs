using AuraStay.Web.Common.Ui;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// Los avisos de resultado de Reservaciones, Reglas de tarifa y Servicios premium.
/// El tiempo es falso: con el reloj real la prueba fallaba al azar en el runner lento de CI.
/// </summary>
public class TimedNoticeTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMilliseconds(200);

    /// <summary>Lo que se espera a que la retirada llegue a ejecutarse.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>Lo que se deja correr al hilo de fondo para ver que algo NO pasa.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(100);

    private readonly FakeTimeProvider _time = new();

    private sealed record Note(string Text);

    private TimedNotice<Note> Create(Action repaint) =>
        new(Lifetime, _time, action => { action(); return Task.CompletedTask; }, repaint);

    /// <summary>
    /// Pasado el plazo, el aviso desaparece y la página se repinta.
    /// </summary>
    [Fact]
    public async Task A_notice_expires_and_repaints()
    {
        var repaints = 0;
        using var repainted = new SemaphoreSlim(0);
        using var notice = Create(() => { Interlocked.Increment(ref repaints); repainted.Release(); });

        notice.Show(new Note("Guardado"));
        Assert.NotNull(notice.Current);

        _time.Advance(Lifetime);

        Assert.True(await repainted.WaitAsync(Patience));
        Assert.Null(notice.Current);
        Assert.Equal(1, Volatile.Read(ref repaints));
    }

    /// <summary>
    /// Un aviso nuevo reinicia la cuenta: el anterior no se lleva por delante al nuevo.
    /// </summary>
    [Fact]
    public async Task A_new_notice_restarts_the_countdown()
    {
        using var repainted = new SemaphoreSlim(0);
        using var notice = Create(() => repainted.Release());

        notice.Show(new Note("Primero"));
        _time.Advance(Lifetime / 2);
        var second = new Note("Segundo");
        notice.Show(second);
        _time.Advance(Lifetime * 0.75);
        await Task.Delay(Settle);

        Assert.Same(second, notice.Current);

        _time.Advance(Lifetime);

        Assert.True(await repainted.WaitAsync(Patience));
        Assert.Null(notice.Current);
    }

    /// <summary>
    /// Al salir de la página no queda ningún repintado pendiente.
    /// </summary>
    [Fact]
    public async Task Disposing_cancels_the_pending_dismissal()
    {
        var repaints = 0;
        var notice = Create(() => Interlocked.Increment(ref repaints));

        notice.Show(new Note("Guardado"));
        notice.Dispose();
        _time.Advance(Lifetime * 2);
        await Task.Delay(Settle);

        Assert.Equal(0, Volatile.Read(ref repaints));
    }

    /// <summary>
    /// Cerrarlo a mano lo quita en el acto, sin esperar al plazo.
    /// </summary>
    [Fact]
    public void Closing_by_hand_clears_it_at_once()
    {
        using var notice = Create(() => { });

        notice.Show(new Note("Guardado"));
        notice.Show(null);

        Assert.Null(notice.Current);
    }
}
