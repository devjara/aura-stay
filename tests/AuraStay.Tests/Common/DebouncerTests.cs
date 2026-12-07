using AuraStay.Web.Common.Ui;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El freno de los buscadores que filtran mientras se teclea.
/// </summary>
public class DebouncerTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(40);

    /// <summary>Lo bastante para que el retardo haya pasado de sobra.</summary>
    private static readonly TimeSpan WellPast = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Una ráfaga de teclas acaba en una sola búsqueda.
    /// </summary>
    [Fact]
    public async Task A_burst_of_keystrokes_runs_once()
    {
        using var debouncer = new Debouncer(Delay);
        var runs = 0;

        foreach (var _ in "Camila")
        {
            debouncer.Debounce(() =>
            {
                Interlocked.Increment(ref runs);
                return Task.CompletedTask;
            });
        }

        await Task.Delay(WellPast);

        Assert.Equal(1, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Se ejecuta lo último que se escribió, no lo primero.
    /// </summary>
    [Fact]
    public async Task The_last_value_of_the_burst_is_the_one_that_runs()
    {
        using var debouncer = new Debouncer(Delay);
        string? searched = null;

        foreach (var term in new[] { "C", "Ca", "Cam", "Camila" })
        {
            var current = term;
            debouncer.Debounce(() =>
            {
                searched = current;
                return Task.CompletedTask;
            });
        }

        await Task.Delay(WellPast);

        Assert.Equal("Camila", searched);
    }

    /// <summary>
    /// Dos pausas de escritura son dos búsquedas.
    /// </summary>
    [Fact]
    public async Task Two_separate_pauses_run_twice()
    {
        using var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        Assert.Equal(2, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Enter no espera, y de paso se lleva por delante lo pendiente.
    /// </summary>
    [Fact]
    public async Task Flushing_runs_now_and_cancels_what_was_waiting()
    {
        using var debouncer = new Debouncer(Delay);
        var pending = 0;
        var flushed = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref pending);
            return Task.CompletedTask;
        });

        await debouncer.FlushAsync(() =>
        {
            Interlocked.Increment(ref flushed);
            return Task.CompletedTask;
        });

        Assert.Equal(1, Volatile.Read(ref flushed));

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref pending));
    }

    /// <summary>
    /// Soltar el campo con una tecla pendiente no dispara la búsqueda.
    /// </summary>
    [Fact]
    public async Task Disposing_cancels_the_pending_search()
    {
        var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        debouncer.Dispose();

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Desechado dos veces no se queja, y después ya no acepta trabajo.
    /// </summary>
    [Fact]
    public async Task A_disposed_debouncer_is_inert()
    {
        var debouncer = new Debouncer(Delay);
        var runs = 0;

        debouncer.Dispose();
        debouncer.Dispose();

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        await Task.Delay(WellPast);

        Assert.Equal(0, Volatile.Read(ref runs));
    }
}
