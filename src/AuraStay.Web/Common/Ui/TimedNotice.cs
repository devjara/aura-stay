namespace AuraStay.Web.Common.Ui;

/// <summary>
/// Aviso de página que se retira solo pasado un plazo. Cada aviso nuevo
/// reinicia la cuenta y cerrarlo a mano sigue funcionando.
/// </summary>
public sealed class TimedNotice<T>(TimeSpan lifetime, TimeProvider time, Func<Action, Task> dispatch, Action repaint) : IDisposable
    where T : class
{
    /// <summary>Lo que dura en pantalla un aviso de resultado.</summary>
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromSeconds(7);

    private readonly Debouncer _timer = new(lifetime, time);
    private bool _disposed;

    public TimedNotice(TimeSpan lifetime, Func<Action, Task> dispatch, Action repaint) : this(lifetime, TimeProvider.System, dispatch, repaint) { }

    public TimedNotice(Func<Action, Task> dispatch, Action repaint) : this(DefaultLifetime, dispatch, repaint) { }

    public T? Current { get; private set; }

    /// <summary>Enseña el aviso, o lo quita si es nulo, y programa su retirada.</summary>
    public void Show(T? notice)
    {
        Current = notice;
        if (notice is null || _disposed)
            return;

        _timer.Debounce(() => dispatch(() =>
        {
            if (_disposed || !ReferenceEquals(Current, notice))
                return;

            Current = null;
            repaint();
        }));
    }

    public void Dispose()
    {
        _disposed = true;
        _timer.Dispose();
    }
}
