namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Deja pasar la última llamada de una ráfaga y descarta las anteriores.
/// </summary>
public sealed class Debouncer(TimeSpan delay, TimeProvider timeProvider) : IDisposable
{
    private readonly TimeSpan _delay = delay;
    private readonly TimeProvider _time = timeProvider;
    private CancellationTokenSource? _pending;
    private bool _disposed;

    /// <summary>El retardo por defecto de un buscador.</summary>
    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(350);

    public Debouncer() : this(DefaultDelay) { }

    public Debouncer(TimeSpan delay) : this(delay, TimeProvider.System) { }

    /// <summary>A dónde va un error de la acción. Sin él, el error se perdería en una tarea que nadie espera.</summary>
    public Func<Exception, Task>? OnError { get; init; }

    /// <summary>
    /// Programa <paramref name="action"/> y cancela lo que hubiera pendiente.
    /// </summary>
    public void Debounce(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_disposed)
            return;

        Cancel();

        var cts = new CancellationTokenSource();
        _pending = cts;

        _ = RunAsync(action, cts);
    }

    /// <summary>
    /// Ejecuta ya, sin esperar, y descarta lo que estuviera pendiente.
    /// </summary>
    public Task FlushAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        Cancel();

        return _disposed ? Task.CompletedTask : action();
    }

    private async Task RunAsync(Func<Task> action, CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(_delay, _time, cts.Token);
            await action();
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (OnError is not null)
        {
            await OnError(ex);
        }
        finally
        {
            if (ReferenceEquals(_pending, cts))
                _pending = null;

            cts.Dispose();
        }
    }

    private void Cancel()
    {
        var pending = _pending;
        _pending = null;

        try
        {
            pending?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Cancel();
    }
}
