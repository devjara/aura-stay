using AuraStay.Web.Common.Ui;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El freno de los buscadores que filtran mientras se teclea. El tiempo es
/// falso: con el reloj real la prueba fallaba en el runner lento de CI.
/// </summary>
public class DebouncerTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(40);

    /// <summary>Lo que se espera a que una búsqueda llegue a ejecutarse.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    /// <summary>Lo que se deja correr al hilo de fondo para ver que algo NO pasa.</summary>
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(100);

    private readonly FakeTimeProvider _time = new();

    /// <summary>
    /// Una ráfaga de teclas acaba en una sola búsqueda.
    /// </summary>
    [Fact]
    public async Task A_burst_of_keystrokes_runs_once()
    {
        using var debouncer = new Debouncer(Delay, _time);
        var runs = 0;
        using var ran = new SemaphoreSlim(0);

        foreach (var _ in "Camila")
        {
            debouncer.Debounce(() =>
            {
                Interlocked.Increment(ref runs);
                ran.Release();
                return Task.CompletedTask;
            });
        }

        _time.Advance(Delay);

        Assert.True(await ran.WaitAsync(Patience));
        await Task.Delay(Settle);
        Assert.Equal(1, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Un error de la búsqueda no se pierde: llega a quien lo maneja.
    /// </summary>
    [Fact]
    public async Task An_error_in_the_action_reaches_the_error_handler()
    {
        var caught = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var debouncer = new Debouncer(Delay, _time) { OnError = ex => { caught.TrySetResult(ex); return Task.CompletedTask; } };

        debouncer.Debounce(() => throw new InvalidOperationException("La base no respondió."));
        _time.Advance(Delay);

        var error = await caught.Task.WaitAsync(Patience);
        Assert.Equal("La base no respondió.", error.Message);
    }

    /// <summary>
    /// Antes de que pase el retardo no se busca nada.
    /// </summary>
    [Fact]
    public async Task Nothing_runs_before_the_delay()
    {
        using var debouncer = new Debouncer(Delay, _time);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        _time.Advance(Delay - TimeSpan.FromMilliseconds(1));
        await Task.Delay(Settle);

        Assert.Equal(0, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Se ejecuta lo último que se escribió, no lo primero.
    /// </summary>
    [Fact]
    public async Task The_last_value_of_the_burst_is_the_one_that_runs()
    {
        using var debouncer = new Debouncer(Delay, _time);
        var searched = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        foreach (var term in new[] { "C", "Ca", "Cam", "Camila" })
        {
            var current = term;
            debouncer.Debounce(() =>
            {
                searched.TrySetResult(current);
                return Task.CompletedTask;
            });
        }

        _time.Advance(Delay);

        Assert.Equal("Camila", await searched.Task.WaitAsync(Patience));
    }

    /// <summary>
    /// Dos pausas de escritura son dos búsquedas.
    /// </summary>
    [Fact]
    public async Task Two_separate_pauses_run_twice()
    {
        using var debouncer = new Debouncer(Delay, _time);
        var runs = 0;
        using var ran = new SemaphoreSlim(0);

        Task Search()
        {
            Interlocked.Increment(ref runs);
            ran.Release();
            return Task.CompletedTask;
        }

        debouncer.Debounce(Search);
        _time.Advance(Delay);
        Assert.True(await ran.WaitAsync(Patience));

        debouncer.Debounce(Search);
        _time.Advance(Delay);
        Assert.True(await ran.WaitAsync(Patience));

        Assert.Equal(2, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Enter no espera, y de paso se lleva por delante lo pendiente.
    /// </summary>
    [Fact]
    public async Task Flushing_runs_now_and_cancels_what_was_waiting()
    {
        using var debouncer = new Debouncer(Delay, _time);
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

        _time.Advance(Delay * 2);
        await Task.Delay(Settle);

        Assert.Equal(0, Volatile.Read(ref pending));
    }

    /// <summary>
    /// Soltar el campo con una tecla pendiente no dispara la búsqueda.
    /// </summary>
    [Fact]
    public async Task Disposing_cancels_the_pending_search()
    {
        var debouncer = new Debouncer(Delay, _time);
        var runs = 0;

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        debouncer.Dispose();

        _time.Advance(Delay * 2);
        await Task.Delay(Settle);

        Assert.Equal(0, Volatile.Read(ref runs));
    }

    /// <summary>
    /// Desechado dos veces no se queja, y después ya no acepta trabajo.
    /// </summary>
    [Fact]
    public async Task A_disposed_debouncer_is_inert()
    {
        var debouncer = new Debouncer(Delay, _time);
        var runs = 0;

        debouncer.Dispose();
        debouncer.Dispose();

        debouncer.Debounce(() =>
        {
            Interlocked.Increment(ref runs);
            return Task.CompletedTask;
        });

        _time.Advance(Delay * 2);
        await Task.Delay(Settle);

        Assert.Equal(0, Volatile.Read(ref runs));
    }
}
