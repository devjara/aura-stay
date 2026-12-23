using AuraStay.Web.Common.Ui.Toasts;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Common;

public sealed class ToastServiceTests
{
    /// <summary>
    /// Un «guardado» se va solo a los cuatro segundos; un error se queda hasta
    /// que la persona lo cierra.
    /// </summary>
    [Fact]
    public void Success_leaves_on_its_own_and_an_error_stays()
    {
        var time = new FakeTimeProvider();
        using var toasts = new ToastService(time);

        toasts.Success("Actividad guardada.");
        toasts.Error("No se pudo guardar.");
        time.Advance(ToastService.SuccessLifetime);

        var left = Assert.Single(toasts.Items);
        Assert.Equal(ToastKind.Error, left.Kind);

        toasts.Dismiss(left.Id);
        Assert.Empty(toasts.Items);
    }

    /// <summary>
    /// Con el ratón o el foco encima el plazo se detiene, y al irse vuelve a
    /// contar entero.
    /// </summary>
    [Fact]
    public void Hovering_pauses_the_clock_and_leaving_restarts_it()
    {
        var time = new FakeTimeProvider();
        using var toasts = new ToastService(time);

        toasts.Success("Actividad guardada.");
        time.Advance(TimeSpan.FromSeconds(3));
        toasts.Pause();
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Single(toasts.Items);

        toasts.Resume();
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.Single(toasts.Items);
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Empty(toasts.Items);
    }

    /// <summary>
    /// Caben tres a la vista: el cuarto saca primero al «guardado» más viejo,
    /// no a un error que nadie ha leído. El mismo texto repetido no se apila.
    /// </summary>
    [Fact]
    public void Only_three_fit_and_errors_outlast_successes()
    {
        using var toasts = new ToastService(new FakeTimeProvider());
        var changes = 0;
        toasts.Changed += () => changes++;

        toasts.Error("Falló la copia.");
        toasts.Success("Uno.");
        toasts.Success("Dos.");
        toasts.Success("Tres.");
        toasts.Success("Tres.");
        toasts.Success("  ");

        Assert.Equal(["Falló la copia.", "Dos.", "Tres."], toasts.Items.Select(t => t.Text));
        Assert.Equal(5, changes);
    }

    /// <summary>
    /// Al cerrar el último con la ✕ el navegador puede no avisar de que el foco
    /// salió: la pausa se quita sola y el siguiente «guardado» sí se va.
    /// </summary>
    [Fact]
    public void Closing_the_last_toast_ends_the_pause()
    {
        var time = new FakeTimeProvider();
        using var toasts = new ToastService(time);

        toasts.Error("No se pudo guardar.");
        toasts.Pause();
        toasts.Dismiss(toasts.Items[0].Id);

        toasts.Success("Actividad guardada.");
        time.Advance(ToastService.SuccessLifetime);

        Assert.Empty(toasts.Items);
    }

    /// <summary>
    /// Un texto largo dura más, con tope de diez segundos.
    /// </summary>
    [Fact]
    public void A_long_success_stays_long_enough_to_read()
    {
        Assert.Equal(ToastService.SuccessLifetime, ToastService.LifetimeOf("Actividad guardada."));
        Assert.Equal(TimeSpan.FromSeconds(6), ToastService.LifetimeOf(new string('a', 100)));
        Assert.Equal(ToastService.LongestLifetime, ToastService.LifetimeOf(new string('a', 500)));
    }
}
