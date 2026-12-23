namespace AuraStay.Web.Common.Ui.Toasts;

/// <summary>Qué dice un aviso breve: que algo salió bien o que falló.</summary>
public enum ToastKind
{
    /// <summary>Se guardó: dura unos segundos y se va solo.</summary>
    Success,

    /// <summary>Falló: se queda hasta que la persona lo cierra.</summary>
    Error
}

/// <summary>Un aviso breve en pantalla.</summary>
public sealed record Toast(Guid Id, ToastKind Kind, string Text);

/// <summary>
/// Los avisos breves de la pestaña («Actividad guardada», «No se pudo guardar»),
/// que pinta <c>ToastHost</c> abajo al centro. Uno por circuito.
/// </summary>
public sealed class ToastService(TimeProvider time) : IDisposable
{
    /// <summary>Cuántos avisos caben a la vista a la vez.</summary>
    public const int Visible = 3;

    /// <summary>Lo que dura en pantalla un aviso de éxito corto.</summary>
    public static readonly TimeSpan SuccessLifetime = TimeSpan.FromSeconds(4);

    /// <summary>Lo más que dura un aviso de éxito, por largo que sea.</summary>
    public static readonly TimeSpan LongestLifetime = TimeSpan.FromSeconds(10);

    private const int ShortText = 60;

    /// <summary>El plazo de un aviso de éxito: crece con el texto para que dé tiempo a leerlo.</summary>
    public static TimeSpan LifetimeOf(string text)
    {
        var lifetime = SuccessLifetime + TimeSpan.FromMilliseconds(50 * Math.Max(0, text.Length - ShortText));
        return lifetime < LongestLifetime ? lifetime : LongestLifetime;
    }

    private readonly Lock _gate = new();
    private readonly List<Toast> _items = [];
    private readonly Dictionary<Guid, ITimer> _timers = [];
    private bool _paused;
    private bool _disposed;

    /// <summary>Algo cambió en la lista. Puede llegar desde un temporizador, fuera del circuito.</summary>
    public event Action? Changed;

    /// <summary>Los avisos a la vista, del más viejo al más nuevo.</summary>
    public IReadOnlyList<Toast> Items
    {
        get { lock (_gate) return [.. _items]; }
    }

    public void Success(string text) => Add(ToastKind.Success, text);

    public void Error(string text) => Add(ToastKind.Error, text);

    public void Dismiss(Guid id)
    {
        bool removed;
        lock (_gate) removed = RemoveLocked(id);
        if (removed) Changed?.Invoke();
    }

    /// <summary>La persona tiene el ratón o el foco encima: el tiempo se detiene.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            _paused = true;
            foreach (var timer in _timers.Values) timer.Dispose();
            _timers.Clear();
        }
    }

    /// <summary>Se fue de encima: cada aviso de éxito vuelve a contar su plazo entero.</summary>
    public void Resume()
    {
        lock (_gate)
        {
            _paused = false;
            foreach (var toast in _items.Where(t => t.Kind == ToastKind.Success)) StartLocked(toast);
        }
    }

    private void Add(ToastKind kind, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        lock (_gate)
        {
            if (_disposed) return;

            foreach (var same in _items.Where(t => t.Text == text).Select(t => t.Id).ToList()) RemoveLocked(same);

            var toast = new Toast(Guid.NewGuid(), kind, text.Trim());
            _items.Add(toast);
            if (kind == ToastKind.Success) StartLocked(toast);

            while (_items.Count > Visible)
                RemoveLocked((_items.FirstOrDefault(t => t.Kind == ToastKind.Success) ?? _items[0]).Id);
        }

        Changed?.Invoke();
    }

    private void StartLocked(Toast toast)
    {
        if (_paused || _disposed || _timers.ContainsKey(toast.Id)) return;
        _timers[toast.Id] = time.CreateTimer(_ => Dismiss(toast.Id), null, LifetimeOf(toast.Text), Timeout.InfiniteTimeSpan);
    }

    private bool RemoveLocked(Guid id)
    {
        if (_timers.Remove(id, out var timer)) timer.Dispose();
        var removed = _items.RemoveAll(t => t.Id == id) > 0;
        if (_items.Count == 0) _paused = false;
        return removed;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            foreach (var timer in _timers.Values) timer.Dispose();
            _timers.Clear();
            _items.Clear();
        }
    }
}
