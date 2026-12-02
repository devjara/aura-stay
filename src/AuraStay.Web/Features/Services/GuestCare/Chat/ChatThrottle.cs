using System.Collections.Concurrent;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Freno contra abusos del chat. Singleton.
/// </summary>
/// <remarks>
/// <para>Tres frenos, todos en memoria del proceso:</para>
/// <list type="bullet">
/// <item>
/// <b>Turno por conversación.</b> Los envíos de una misma estancia pasan de
/// uno en uno, así que «contar los del último minuto y luego guardar» no se
/// puede saltar con una ráfaga en paralelo. Son 64 cerrojos repartidos por
/// hash: la memoria no crece con el número de estancias.
/// </item>
/// <item>
/// <b>Pausa por basura.</b> Tras <see cref="MaxStrikes"/> mensajes basura en
/// <see cref="StrikeWindow"/>, la estancia queda <see cref="Cooldown"/> sin
/// poder escribir.
/// </item>
/// <item>
/// <b>Intentos de PIN por conexión.</b> <see cref="MaxPinAttemptsPerClient"/>
/// cada <see cref="PinWindow"/>, sumando todas las unidades. Es lo que frena a
/// quien prueba PINs en varias unidades a la vez, y lo que hace caro bloquear
/// a propósito el portal de otros.
/// </item>
/// </list>
/// <para>
/// <b>Límites del diseño.</b> Con varias instancias, cada una lleva su
/// cuenta: el turno y los contadores pasan a Redis con el backplane. Detrás de
/// un proxy sin <c>ForwardedHeaders</c> todos los huéspedes llegan con la misma
/// IP; por eso el límite por conexión es holgado. Los límites que tienen que
/// sobrevivir a un reinicio (mensajes por minuto, bloqueo del PIN) viven en
/// SQL, no aquí.
/// </para>
/// </remarks>
public sealed class ChatThrottle(TimeProvider clock)
{
    public const int MaxStrikes = 3;
    public static readonly TimeSpan StrikeWindow = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    public const int MaxPinAttemptsPerClient = 30;
    public static readonly TimeSpan PinWindow = TimeSpan.FromMinutes(15);

    private const int Stripes = 64;
    private const int PruneAbove = 10_000;

    private readonly SemaphoreSlim[] _turns = [.. Enumerable.Range(0, Stripes).Select(_ => new SemaphoreSlim(1, 1))];
    private readonly ConcurrentDictionary<Guid, Window> _strikes = new();
    private readonly ConcurrentDictionary<string, Window> _pinAttempts = new();

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Espera el turno de envío de una estancia. Se suelta con <c>Dispose</c>.</summary>
    public async Task<IDisposable> EnterAsync(Guid bookingId, CancellationToken ct = default)
    {
        var turn = _turns[(bookingId.GetHashCode() & int.MaxValue) % Stripes];
        await turn.WaitAsync(ct);
        return new Release(turn);
    }

    /// <summary>Hasta cuándo está en pausa una estancia, o <c>null</c> si puede escribir.</summary>
    public DateTime? PausedUntil(Guid bookingId) =>
        _strikes.TryGetValue(bookingId, out var window) ? window.PausedUntil(Now) : null;

    /// <summary>Anota un mensaje basura. Devuelve hasta cuándo queda en pausa, si le tocó.</summary>
    public DateTime? Strike(Guid bookingId)
    {
        Prune(_strikes);
        return _strikes.GetOrAdd(bookingId, _ => new Window()).Add(Now, StrikeWindow, MaxStrikes, Cooldown);
    }

    /// <summary>
    /// Cuenta un intento de PIN de una conexión.
    /// </summary>
    /// <returns><c>false</c> si esa conexión ya gastó sus intentos.</returns>
    /// <remarks>Sin IP conocida no se limita: un cubo compartido castigaría a todos.</remarks>
    public bool TryPinAttempt(string? client)
    {
        if (string.IsNullOrEmpty(client)) return true;
        Prune(_pinAttempts);
        return _pinAttempts.GetOrAdd(client, _ => new Window()).Add(Now, PinWindow, MaxPinAttemptsPerClient + 1, PinWindow) is null;
    }

    // Que una avalancha de claves distintas no haga crecer la memoria sin fin.
    private void Prune<TKey>(ConcurrentDictionary<TKey, Window> windows) where TKey : notnull
    {
        if (windows.Count <= PruneAbove) return;
        var now = Now;
        foreach (var (key, window) in windows)
            if (window.IsIdle(now)) windows.TryRemove(key, out _);
    }

    private sealed class Release(SemaphoreSlim turn) : IDisposable
    {
        private int _released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0) turn.Release();
        }
    }

    /// <summary>Ventana deslizante con pausa.</summary>
    private sealed class Window
    {
        private readonly Lock _gate = new();
        private readonly Queue<DateTime> _hits = new();
        private DateTime? _pausedUntil;

        public DateTime? PausedUntil(DateTime now)
        {
            lock (_gate) return _pausedUntil > now ? _pausedUntil : null;
        }

        /// <summary>Suma un golpe. Si ya estaba en pausa o el golpe llega a <paramref name="limit"/>, devuelve hasta cuándo.</summary>
        public DateTime? Add(DateTime now, TimeSpan span, int limit, TimeSpan pause)
        {
            lock (_gate)
            {
                if (_pausedUntil > now) return _pausedUntil;
                while (_hits.Count > 0 && _hits.Peek() <= now - span) _hits.Dequeue();
                _hits.Enqueue(now);
                if (_hits.Count < limit) return null;

                _hits.Clear();
                _pausedUntil = now + pause;
                return _pausedUntil;
            }
        }

        public bool IsIdle(DateTime now)
        {
            lock (_gate) return !(_pausedUntil > now) && _hits.All(h => h <= now - TimeSpan.FromHours(1));
        }
    }
}
