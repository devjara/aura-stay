using AuraStay.Web.Common.Ui;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// Los avisos de resultado de Reservaciones, Reglas de tarifa y Servicios premium.
/// </summary>
public class TimedNoticeTests
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMilliseconds(200);

    /// <summary>Lo bastante para que el plazo haya pasado de sobra.</summary>
    private static readonly TimeSpan WellPast = TimeSpan.FromMilliseconds(800);

    private sealed record Note(string Text);

    private static TimedNotice<Note> Create(Action repaint) =>
        new(Lifetime, action => { action(); return Task.CompletedTask; }, repaint);

    /// <summary>
    /// Pasado el plazo, el aviso desaparece y la página se repinta.
    /// </summary>
    [Fact]
    public async Task A_notice_expires_and_repaints()
    {
        var repaints = 0;
        using var notice = Create(() => repaints++);

        notice.Show(new Note("Guardado"));
        Assert.NotNull(notice.Current);

        await Task.Delay(WellPast);

        Assert.Null(notice.Current);
        Assert.Equal(1, repaints);
    }

    /// <summary>
    /// Un aviso nuevo reinicia la cuenta: el anterior no se lleva por delante al nuevo.
    /// </summary>
    [Fact]
    public async Task A_new_notice_restarts_the_countdown()
    {
        using var notice = Create(() => { });

        notice.Show(new Note("Primero"));
        await Task.Delay(Lifetime / 2);
        var second = new Note("Segundo");
        notice.Show(second);
        await Task.Delay(Lifetime * 0.75);

        Assert.Same(second, notice.Current);

        await Task.Delay(WellPast);
        Assert.Null(notice.Current);
    }

    /// <summary>
    /// Al salir de la página no queda ningún repintado pendiente.
    /// </summary>
    [Fact]
    public async Task Disposing_cancels_the_pending_dismissal()
    {
        var repaints = 0;
        var notice = Create(() => repaints++);

        notice.Show(new Note("Guardado"));
        notice.Dispose();
        await Task.Delay(WellPast);

        Assert.Equal(0, repaints);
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
