using System.Collections.Concurrent;

namespace AuraStay.Web.Common.Security;

/// <summary>Resultado de consultar el freno antes de validar credenciales.</summary>
/// <param name="Blocked">Hay que rechazar el intento sin tocar la base.</param>
/// <param name="RetryAfter">Cuánto falta para poder reintentar.</param>
public readonly record struct ThrottleVerdict(bool Blocked, TimeSpan RetryAfter);

/// <summary>
/// Freno de intentos de inicio de sesión, por cuenta y por IP.
/// </summary>
/// <remarks>
/// <b>Dos cubos con límites distintos a propósito.</b> El de la cuenta es
/// estrecho (pocos fallos) porque protege una contraseña concreta. El de la IP
/// es mucho más ancho porque en un hotel todo el personal sale por la misma IP
/// pública: con el mismo límite en los dos, una recepcionista que se equivoca
/// tres veces dejaría a sus compañeros fuera, y el freno pensado para frenar
/// ataques acabaría tumbando la operación.
///
/// <b>El propio freno es un vector de denegación de servicio</b> si se escribe
/// ingenuamente: quien envíe un millón de correos distintos llena el
/// diccionario hasta agotar la memoria del servidor. De ahí el tope de
/// entradas y la poda: al llegar al tope se descartan las más antiguas.
///
/// En memoria y por instancia. Con varias instancias detrás de un balanceador
/// el límite efectivo se multiplica por el número de nodos; cuando eso pase,
/// esto se cambia por un contador compartido (Redis) sin tocar quien lo llama.
/// </remarks>
public sealed class LoginThrottle(TimeProvider? clock = null)
{
    /// <summary>Fallos por cuenta antes de bloquear.</summary>
    public const int AccountAttempts = 5;

    /// <summary>
    /// Fallos por IP antes de bloquear. Alto porque varios empleados comparten
    /// la IP pública del hotel.
    /// </summary>
    public const int AddressAttempts = 30;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Lockout = TimeSpan.FromMinutes(1);
    private const int MaxTrackedKeys = 20_000;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);

    private sealed class Bucket
    {
        public readonly Lock Gate = new();
        public readonly List<DateTimeOffset> Failures = [];
        public DateTimeOffset LastTouched;
    }

    /// <summary>
    /// ¿Se puede intentar? Se consulta <b>antes</b> de buscar el usuario, para
    /// que un ataque no llegue ni a la base de datos ni al hash.
    /// </summary>
    public ThrottleVerdict Check(string email, string? address)
    {
        var now = _clock.GetUtcNow();

        var worst = TimeSpan.Zero;

        foreach (var (key, limit) in Keys(email, address))
        {
            var retry = RetryAfterFor(key, limit, now);

            if (retry > worst)
                worst = retry;
        }

        return new ThrottleVerdict(worst > TimeSpan.Zero, worst);
    }

    /// <summary>Apunta un intento fallido en los dos cubos.</summary>
    public void RegisterFailure(string email, string? address)
    {
        var now = _clock.GetUtcNow();

        foreach (var (key, _) in Keys(email, address))
        {
            var bucket = _buckets.GetOrAdd(key, _ => new Bucket());

            lock (bucket.Gate)
            {
                bucket.Failures.RemoveAll(at => now - at > Window);
                bucket.Failures.Add(now);
                bucket.LastTouched = now;
            }
        }

        PruneIfCrowded(now);
    }

    /// <summary>
    /// Limpia el cubo de la cuenta tras entrar bien.
    /// </summary>
    /// <remarks>
    /// Solo el de la cuenta. El de la IP se deja intacto a propósito: si
    /// entrar con una credencial válida reiniciara el contador de la dirección,
    /// a quien tenga una cuenta cualquiera le bastaría intercalar un acceso
    /// correcto cada pocos intentos para probar contraseñas de los demás sin
    /// límite.
    /// </remarks>
    public void RegisterSuccess(string email)
    {
        _buckets.TryRemove(AccountKey(email), out _);
    }

    private static string AccountKey(string email) => "cuenta:" + email.Trim().ToLowerInvariant();

    private static IEnumerable<(string Key, int Limit)> Keys(string email, string? address)
    {
        yield return (AccountKey(email), AccountAttempts);

        if (!string.IsNullOrWhiteSpace(address))
            yield return ("ip:" + address, AddressAttempts);
    }

    private TimeSpan RetryAfterFor(string key, int limit, DateTimeOffset now)
    {
        if (!_buckets.TryGetValue(key, out var bucket))
            return TimeSpan.Zero;

        lock (bucket.Gate)
        {
            bucket.Failures.RemoveAll(at => now - at > Window);

            if (bucket.Failures.Count < limit)
                return TimeSpan.Zero;

            var until = bucket.Failures[^1] + Lockout;

            return until > now ? until - now : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Poda cuando el diccionario crece de más, para que llenarlo de correos
    /// inventados no agote la memoria.
    /// </summary>
    private void PruneIfCrowded(DateTimeOffset now)
    {
        if (_buckets.Count <= MaxTrackedKeys)
            return;

        foreach (var entry in _buckets.ToArray())
        {
            var stale = false;

            lock (entry.Value.Gate)
            {
                entry.Value.Failures.RemoveAll(at => now - at > Window);
                stale = entry.Value.Failures.Count == 0;
            }

            if (stale)
                _buckets.TryRemove(entry.Key, out _);
        }

        // Si tras la poda sigue lleno, es un ataque en curso: se tiran las
        // entradas más antiguas. Perder un contador antiguo es preferible a
        // quedarse sin memoria, y el cubo de la IP del atacante es reciente,
        // así que sobrevive.
        if (_buckets.Count <= MaxTrackedKeys)
            return;

        foreach (var entry in _buckets.ToArray()
                     .OrderBy(e => e.Value.LastTouched)
                     .Take(_buckets.Count - MaxTrackedKeys))
        {
            _buckets.TryRemove(entry.Key, out _);
        }
    }
}
