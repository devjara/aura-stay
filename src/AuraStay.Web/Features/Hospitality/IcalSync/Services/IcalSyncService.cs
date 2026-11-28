using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.IcalSync.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>
/// Sincronización iCal contra SQL Server, con la descarga simulada.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.IcalFeeds</c> y <c>core.Units</c>
/// llevan filtro global por propiedad en <see cref="AppDbContext"/>, así que
/// ninguna lectura de este archivo nombra <c>PropertyId</c>. Al escribir sí
/// hace falta, y sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>Lo que es de verdad y lo que no.</b> Los feeds, el interruptor, los
/// tokens de exportación y el resultado de cada sincronización se guardan en
/// la base y sobreviven a recargar la página. Lo que está simulado es la
/// descarga del <c>.ics</c> remoto: no sale una sola petición HTTP de aquí.
/// </para>
/// <para>
/// <b>Y no inventa bloqueos.</b> Una sincronización de verdad escribiría las
/// fechas importadas en <c>core.ManualBlocks</c> con
/// <see cref="D.BlockKind.ExternalIcal"/>, que es para lo que existe ese
/// valor. La simulación no lo hace a propósito: esa tabla la leen
/// Disponibilidad, el calendario y el reporte de ocupación, y meterles
/// bloqueos inventados haría que tres pantallas enseñaran fechas ocupadas
/// que nadie reservó. Por eso el contador de bloqueos externos sale de
/// <c>LastEventCount</c> y no de una consulta de bloqueos: dice lo que los
/// feeds declararon traer, que es lo único que aquí se sabe de verdad.
/// </para>
/// </remarks>
public sealed class IcalSyncService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly ILogger<IcalSyncService> _log;

    public IcalSyncService(AppDbContext db, ITenantContext tenant, ILogger<IcalSyncService> log)
    {
        _db = db;
        _tenant = tenant;
        _log = log;
    }

    /// <summary>Cada cuánto se sincroniza sola, según el alcance V1.</summary>
    public const int AutoSyncMinutes = 15;

    // ───────────────────────── Lecturas ─────────────────────────

    /// <summary>Los feeds con el nombre y la categoría de su unidad resueltos.</summary>
    public async Task<IReadOnlyList<FeedRow>> FeedsAsync(CancellationToken ct = default) =>
        await (from f in _db.IcalFeeds.AsNoTracking()
               join u in _db.Units.AsNoTracking() on f.UnitId equals u.Id
               join c in _db.UnitCategories.AsNoTracking() on u.UnitCategoryId equals c.Id
               orderby u.Name, f.Platform
               select new FeedRow(
                   f.Id,
                   f.UnitId,
                   u.Name,
                   c.Name,
                   f.Platform,
                   f.ImportUrl ?? "",
                   f.IsActive,
                   f.LastSyncedAtUtc,
                   f.LastSyncStatus,
                   f.LastSyncError,
                   f.LastEventCount))
            .ToListAsync(ct);

    /// <summary>
    /// Las unidades vendibles, para los desplegables y la pestaña de exportación.
    /// </summary>
    /// <remarks>
    /// Deja fuera las inactivas: conectar un calendario a una unidad que no se
    /// vende solo sirve para que la OTA publique algo que no existe.
    /// </remarks>
    public async Task<IReadOnlyList<ExportRow>> UnitsAsync(CancellationToken ct = default) =>
        await (from u in _db.Units.AsNoTracking()
               join c in _db.UnitCategories.AsNoTracking() on u.UnitCategoryId equals c.Id
               where u.Status != D.UnitStatus.Inactive
               orderby u.Name
               select new ExportRow(u.Id, u.Name, c.Name, u.IcalExportToken))
            .ToListAsync(ct);

    public async Task<IcalKpis> KpisAsync(CancellationToken ct = default)
    {
        var feeds = await FeedsAsync(ct);
        var units = await UnitsAsync(ct);

        var active = feeds.Where(f => f.IsActive).ToList();

        return new IcalKpis(
            ActiveFeeds: active.Count,

            // Una unidad cuenta como cubierta con un solo feed encendido: con
            // dos OTAs conectadas sigue siendo una unidad, no dos.
            CoveredUnits: active.Select(f => f.UnitId).Distinct().Count(),
            TotalUnits: units.Count,
            HealthyFeeds: feeds.Count(f => f.Health == FeedHealth.Healthy),
            FailingFeeds: feeds.Count(f => f.Health == FeedHealth.Failing),

            // La más reciente de todas: es «cuándo se miró por última vez», no
            // «cuándo se miró esta».
            LastSyncUtc: feeds.Max(f => f.LastSyncedAtUtc),
            ExternalBlocks: active.Sum(f => f.EventCount));
    }

    // ───────────────────────── Escrituras ─────────────────────────

    /// <summary>
    /// Da de alta o actualiza un feed.
    /// </summary>
    /// <remarks>
    /// Devuelve el mensaje de error cuando la unidad ya tiene esa plataforma
    /// conectada, en vez de dejar que reviente el índice único
    /// <c>(UnitId, Platform)</c> con un error de SQL que no dice nada.
    /// </remarks>
    public async Task<string?> SaveAsync(FeedDraft draft, CancellationToken ct = default)
    {
        var url = (draft.Url ?? "").Trim();

        if (url.Length == 0)
            return "Hace falta la dirección del calendario.";

        var clash = await _db.IcalFeeds
            .AnyAsync(f => f.UnitId == draft.UnitId
                        && f.Platform == draft.Platform
                        && f.Id != (draft.Id ?? Guid.Empty), ct);

        if (clash)
            return $"Esa unidad ya tiene un calendario de {PlatformText.Label(draft.Platform)} conectado.";

        if (draft.Id is { } id)
        {
            var feed = await _db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

            if (feed is null)
                return "Ese calendario ya no existe.";

            // Cambiar la dirección invalida lo que sabíamos del anterior: el
            // «error» o los «4 eventos» de antes hablaban de otro enlace.
            if (!string.Equals(feed.ImportUrl, url, StringComparison.Ordinal))
            {
                feed.LastSyncedAtUtc = null;
                feed.LastSyncStatus = null;
                feed.LastSyncError = null;
                feed.LastEventCount = 0;
            }

            feed.UnitId = draft.UnitId;
            feed.Platform = draft.Platform;
            feed.ImportUrl = url;
            feed.IsActive = draft.IsActive;
        }
        else
        {
            _db.IcalFeeds.Add(new E.IcalFeed
            {
                Id = Guid.NewGuid(),
                PropertyId = await PropertyIdAsync(ct),
                UnitId = draft.UnitId,
                Platform = draft.Platform,
                ImportUrl = url,
                IsActive = draft.IsActive,

                // La columna es obligatoria y única desde la migración
                // inicial, cuando el token de exportación vivía en el feed.
                // Hoy el enlace que se publica es el de la unidad, así que
                // esto solo cumple la restricción.
                ExportToken = NewToken()
            });
        }

        await _db.SaveChangesAsync(ct);

        return null;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var feed = await _db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

        if (feed is null)
            return;

        // Borrado físico: un feed no tiene historial que conservar, y dejarlo
        // marcado ocuparía su hueco en el índice único (UnitId, Platform), de
        // modo que reconectar esa misma OTA fallaría sin explicación.
        _db.IcalFeeds.Remove(feed);

        await _db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        var feed = await _db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

        if (feed is null)
            return;

        feed.IsActive = active;

        await _db.SaveChangesAsync(ct);
    }

    // ───────────────────── Sincronización simulada ─────────────────────

    /// <summary>
    /// Sincroniza un feed y devuelve cómo le fue.
    /// </summary>
    public async Task<FeedHealth> SyncAsync(Guid id, CancellationToken ct = default)
    {
        var feed = await _db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

        if (feed is null)
            return FeedHealth.Pending;

        Apply(feed, Probe(feed.ImportUrl ?? ""));

        await _db.SaveChangesAsync(ct);

        return feed.LastSyncStatus == D.SyncStatus.Error ? FeedHealth.Failing : FeedHealth.Healthy;
    }

    /// <summary>
    /// Sincroniza todos los feeds encendidos. Devuelve cuántos fueron y cuántos fallaron.
    /// </summary>
    /// <remarks>
    /// Los pausados se saltan: están apagados precisamente para que nadie los
    /// consulte, y «sincronizar todo» no debería encenderlos por la puerta de
    /// atrás.
    /// </remarks>
    public async Task<(int Total, int Failed)> SyncAllAsync(CancellationToken ct = default) =>
        await SyncManyAsync(f => f.IsActive, ct);

    /// <summary>Reintenta solo los que fallaron.</summary>
    public async Task<(int Total, int Failed)> RetryFailedAsync(CancellationToken ct = default) =>
        await SyncManyAsync(f => f.IsActive && f.LastSyncStatus == D.SyncStatus.Error, ct);

    private async Task<(int Total, int Failed)> SyncManyAsync(
        System.Linq.Expressions.Expression<Func<E.IcalFeed, bool>> which,
        CancellationToken ct)
    {
        var feeds = await _db.IcalFeeds.Where(which).ToListAsync(ct);

        var failed = 0;

        foreach (var feed in feeds)
        {
            var probe = Probe(feed.ImportUrl ?? "");

            Apply(feed, probe);

            if (!probe.Ok)
                failed++;
        }

        await _db.SaveChangesAsync(ct);

        _log.LogInformation(
            "Sincronización iCal simulada: {Total} feeds, {Failed} con error.",
            feeds.Count, failed);

        return (feeds.Count, failed);
    }

    private static void Apply(E.IcalFeed feed, UrlProbe probe)
    {
        feed.LastSyncedAtUtc = DateTime.UtcNow;

        if (probe.Ok)
        {
            feed.LastSyncStatus = D.SyncStatus.Ok;
            feed.LastSyncError = null;
            feed.LastEventCount = probe.Events;

            return;
        }

        feed.LastSyncStatus = D.SyncStatus.Error;
        feed.LastSyncError = probe.Message;

        // Lo que se importó la última vez que fue bien se queda: esas fechas
        // siguen bloqueadas aunque hoy no se haya podido conectar, y ponerlo a
        // cero diría que la unidad quedó libre.
    }

    /// <summary>
    /// Lo que haría la descarga, decidido solo a partir de la dirección.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Es el único punto simulado, y es determinista a propósito: la misma
    /// dirección da siempre el mismo resultado. Con un resultado al azar, un
    /// feed sano se pondría rojo solo y «Reintentar fallidos» parecería
    /// arreglar cosas que nunca estuvieron rotas.
    /// </para>
    /// <para>
    /// Las reglas, por orden:
    /// 1. No es una <c>https://</c> absoluta → enlace inválido.
    /// 2. La ruta no acaba en <c>.ics</c> → no es un calendario.
    /// 3. El host acaba en <c>.invalid</c> → no se pudo conectar. Ese sufijo
    ///    lo reserva el RFC 2606 para que nunca exista de verdad, así que es
    ///    el que usa la base de ejemplo para tener un feed roto de manera
    ///    estable.
    /// 4. Si no, correcto, con un número de eventos estable sacado de la
    ///    propia dirección.
    /// </para>
    /// </remarks>
    public static UrlProbe Probe(string url)
    {
        var trimmed = (url ?? "").Trim();

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return new UrlProbe(false, "El enlace debe ser una dirección https:// completa.", 0);

        if (!uri.AbsolutePath.EndsWith(".ics", StringComparison.OrdinalIgnoreCase))
            return new UrlProbe(false, "La dirección no devuelve un calendario .ics.", 0);

        if (uri.Host.EndsWith(".invalid", StringComparison.OrdinalIgnoreCase))
            return new UrlProbe(false, "No se pudo conectar con el servidor del calendario.", 0);

        var events = StableCount(trimmed);

        return new UrlProbe(true, $"Enlace válido · {events} eventos detectados", events);
    }

    /// <summary>Entre 1 y 7 eventos, siempre los mismos para la misma dirección.</summary>
    private static int StableCount(string url)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));

        return 1 + (hash[0] % 7);
    }

    // ───────────────────── Exportación ─────────────────────

    /// <summary>
    /// Devuelve el token de la unidad, creándolo la primera vez que se pide.
    /// </summary>
    public async Task<string?> EnsureTokenAsync(Guid unitId, CancellationToken ct = default)
    {
        var unit = await _db.Units.FirstOrDefaultAsync(u => u.Id == unitId, ct);

        if (unit is null)
            return null;

        if (unit.IcalExportToken is { Length: > 0 })
            return unit.IcalExportToken;

        unit.IcalExportToken = NewToken();

        await _db.SaveChangesAsync(ct);

        return unit.IcalExportToken;
    }

    /// <summary>
    /// Cambia el token por uno nuevo, invalidando el enlace anterior.
    /// </summary>
    public async Task<string?> RegenerateTokenAsync(Guid unitId, CancellationToken ct = default)
    {
        var unit = await _db.Units.FirstOrDefaultAsync(u => u.Id == unitId, ct);

        if (unit is null)
            return null;

        unit.IcalExportToken = NewToken();

        await _db.SaveChangesAsync(ct);

        _log.LogInformation("Token iCal regenerado para la unidad {UnitId}.", unitId);

        return unit.IcalExportToken;
    }

    /// <summary>
    /// Un <c>.ics</c> de ejemplo con las reservas y bloqueos reales de la unidad.
    /// </summary>
    /// <remarks>
    /// Se arma aquí y no en el componente porque sale de la base: la vista
    /// previa enseña lo que la OTA vería de verdad, no un texto de adorno.
    /// Solo las próximas fechas y como mucho ocho, que es lo que cabe leer en
    /// un modal.
    ///
    /// Las fechas van en <c>VALUE=DATE</c>, sin hora: es lo que evita que una
    /// OTA en otro huso mueva un día la llegada.
    /// </remarks>
    public async Task<string> PreviewAsync(Guid unitId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);

        var unit = await _db.Units.AsNoTracking()
            .Where(u => u.Id == unitId)
            .Select(u => new { u.Name, u.IcalExportToken })
            .FirstOrDefaultAsync(ct);

        if (unit is null)
            return "";

        var bookings = await _db.Bookings.AsNoTracking()
            .Where(b => b.UnitId == unitId
                     && b.Status != D.BookingStatus.Cancelled
                     && b.CheckOut > today)
            .OrderBy(b => b.CheckIn)
            .Take(6)
            .Select(b => new { b.BookingCode, b.CheckIn, b.CheckOut })
            .ToListAsync(ct);

        var blocks = await _db.ManualBlocks.AsNoTracking()
            .Where(m => m.UnitId == unitId && m.ExportToIcal && m.EndDate > today)
            .OrderBy(m => m.StartDate)
            .Take(2)
            .Select(m => new { m.Id, m.StartDate, m.EndDate })
            .ToListAsync(ct);

        var sb = new StringBuilder();

        sb.AppendLine("BEGIN:VCALENDAR");
        sb.AppendLine("VERSION:2.0");
        sb.AppendLine("PRODID:-//AuraStay//Sincronización iCal//ES");
        sb.AppendLine("CALSCALE:GREGORIAN");
        sb.AppendLine($"X-WR-CALNAME:{unit.Name}");

        foreach (var b in bookings)
            Event(sb, $"booking-{b.BookingCode}", b.CheckIn, b.CheckOut, $"Reservado · {b.BookingCode}");

        foreach (var m in blocks)
            Event(sb, $"block-{m.Id:N}", m.StartDate, m.EndDate, "No disponible");

        if (bookings.Count == 0 && blocks.Count == 0)
            sb.AppendLine("X-AURASTAY-EMPTY:Sin fechas ocupadas a partir de hoy");

        sb.Append("END:VCALENDAR");

        return sb.ToString();
    }

    private static void Event(StringBuilder sb, string uid, DateOnly from, DateOnly to, string summary)
    {
        sb.AppendLine("BEGIN:VEVENT");
        sb.AppendLine($"UID:{uid}@aurastay");
        sb.AppendLine($"DTSTART;VALUE=DATE:{from:yyyyMMdd}");

        // DTEND es exclusivo en iCalendar, igual que CheckOut y que EndDate en
        // el modelo, así que la fecha pasa tal cual: sumarle un día bloquearía
        // la noche en que la unidad vuelve a estar libre.
        sb.AppendLine($"DTEND;VALUE=DATE:{to:yyyyMMdd}");
        sb.AppendLine($"SUMMARY:{summary}");
        sb.AppendLine("END:VEVENT");
    }

    // ───────────────────────── Apoyo ─────────────────────────

    /// <summary>
    /// Token de 32 caracteres hexadecimales, de un generador criptográfico.
    /// </summary>
    /// <remarks>
    /// El enlace de exportación es público: quien lo tenga ve las fechas
    /// ocupadas de esa unidad sin autenticarse. Por eso el token es lo único
    /// que lo protege y no puede salir de <c>Random</c>, que es predecible.
    /// </remarks>
    private static string NewToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    /// <summary>
    /// La propiedad en la que se escribe.
    /// </summary>
    /// <remarks>
    /// Un SuperAdmin no tiene propiedad activa, así que se toma la de la
    /// unidad que se está conectando en vez de inventar una.
    /// </remarks>
    private async Task<Guid> PropertyIdAsync(CancellationToken ct)
    {
        if (_tenant.PropertyId is { } mine)
            return mine;

        return await _db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstAsync(ct);
    }
}
