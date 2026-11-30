namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Deja pasar la última llamada de una ráfaga y descarta las anteriores.
/// </summary>
/// <remarks>
/// <para>
/// Para los buscadores que filtran mientras se teclea. Sin esto, «Camila» son
/// seis consultas de las que solo la última importa: las cinco primeras ya
/// están obsoletas cuando vuelven, y en una lista de verdad son cinco viajes
/// a la base por una respuesta que nadie llega a leer.
/// </para>
/// <para>
/// <b>Cada llamada cancela la anterior.</b> El reloj se reinicia en cada
/// tecla, así que una persona escribiendo seguido dispara una sola vez, al
/// parar. Es un «debounce», no un «throttle»: aquí interesa lo que acabó de
/// escribir, no una muestra cada medio segundo.
/// </para>
/// <para>
/// <b>La acción no vuelve sola al circuito.</b> El retardo corre fuera del
/// hilo de renderizado de Blazor, así que lo que se le pase tiene que
/// envolverse en <c>InvokeAsync</c> o tocará el estado del componente desde
/// donde no debe. Es responsabilidad de quien llama, no de esta clase, porque
/// esta no conoce ningún componente.
/// </para>
/// </remarks>
public sealed class Debouncer(TimeSpan delay) : IDisposable
{
    private readonly TimeSpan _delay = delay;
    private CancellationTokenSource? _pending;
    private bool _disposed;

    /// <summary>El retardo por defecto de un buscador.</summary>
    /// <remarks>
    /// 350 ms. Por debajo de 250 una mecanógrafa rápida sigue disparando entre
    /// palabra y palabra; por encima de 500 se nota el retraso y da la
    /// sensación de que el buscador no responde.
    /// </remarks>
    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(350);

    public Debouncer() : this(DefaultDelay) { }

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
    /// <remarks>
    /// Para el Enter y para el botón de limpiar: quien pulsa Enter ya decidió,
    /// y hacerle esperar el retardo es el tipo de medio segundo que se nota.
    /// </remarks>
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
            await Task.Delay(_delay, cts.Token);
            await action();
        }
        catch (OperationCanceledException)
        {
            // Llegó otra tecla antes de tiempo. Es el caso normal, no un fallo.
        }
        finally
        {
            // Solo si sigue siendo el vigente: si ya lo sustituyó otro, ese
            // otro es el dueño de _pending y no se le puede quitar de debajo.
            if (ReferenceEquals(_pending, cts))
                _pending = null;

            cts.Dispose();
        }
    }

    private void Cancel()
    {
        var pending = _pending;
        _pending = null;

        // Puede estar ya desechado por su propio `finally` si se cruzaron:
        // cancelar algo que terminó es inofensivo, pero hay que atraparlo.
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
