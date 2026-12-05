using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.IcalSync.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.IcalSync.Services;

/// <summary>Cómo le fue a un feed: los eventos que trajo, el error, y las reservas con las que choca.</summary>
public sealed record IcalSyncOutcome(bool Ok, int Events, string? Error, IReadOnlyList<string> Conflicts)
{
    public static IcalSyncOutcome Failed(string error) => new(false, 0, error, []);
}

/// <summary>
/// La sincronización iCal de verdad: descarga, lectura y bloqueos.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sin filtro de propiedad, a propósito.</b> La usa también el trabajo en
/// segundo plano, que no tiene sesión: cada lectura dice el feed o la unidad
/// por su id, e <see cref="IcalSyncService"/> comprueba antes que el feed sea
/// de la propiedad de quien pulsa el botón.
/// </para>
/// <para>
/// <b>Cada feed reemplaza lo suyo.</b> Los bloqueos <see cref="D.BlockKind.ExternalIcal"/>
/// llevan <c>IcalFeedId</c> y <c>ExternalUid</c>. En cada vuelta se borran los
/// suyos que la OTA ya no declara y se crean los nuevos. Los que ya
/// terminaron no se tocan: son historia y los lee el reporte de ocupación.
/// </para>
/// <para>
/// <b>Un error no libera fechas.</b> Si la descarga falla, los bloqueos de la
/// última vuelta buena se quedan: dejarlas libres porque la OTA no contestó
/// sería abrir la puerta a vender dos veces.
/// </para>
/// </remarks>
public sealed class IcalFeedSync(IDbContextFactory<AppDbContext> factory, IHttpClientFactory http, IIcalAlerts alerts, ILogger<IcalFeedSync> log)
{
    /// <summary>El nombre del <see cref="HttpClient"/> configurado en <c>Program.cs</c>.</summary>
    public const string ClientName = "ical";

    /// <summary>Cuánto se espera a la OTA.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    // ───────────────────────── Importar ─────────────────────────

    /// <summary>Sincroniza un feed y guarda el resultado en él.</summary>
    public async Task<IcalSyncOutcome> SyncAsync(Guid feedId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var feed = await db.IcalFeeds.IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == feedId, ct);

        if (feed is null)
            return IcalSyncOutcome.Failed("Ese calendario ya no existe.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var parsed = await DownloadAsync(feed.ImportUrl, today, ct);
        var outcome = parsed.Ok
            ? await ReplaceBlocksAsync(db, feed, parsed.Ranges, today, ct)
            : IcalSyncOutcome.Failed(parsed.Error!);

        // Cómo estaba antes: los avisos son de cambios, no de estados.
        var wasStatus = feed.LastSyncStatus;
        var wasMessage = feed.LastSyncError;

        feed.LastSyncedAtUtc = DateTime.UtcNow;

        if (outcome.Ok)
        {
            feed.LastSyncStatus = D.SyncStatus.Ok;
            feed.LastEventCount = outcome.Events;

            // Un aviso con estado correcto: la sincronización fue bien, pero
            // la OTA tiene vendidas noches que aquí también lo están.
            feed.LastSyncError = outcome.Conflicts.Count == 0
                ? null
                : Trim($"Choca con {string.Join(", ", outcome.Conflicts)}: revisa una posible sobreventa.", 500);
        }
        else
        {
            feed.LastSyncStatus = D.SyncStatus.Error;
            feed.LastSyncError = Trim(outcome.Error!, 500);
        }

        await db.SaveChangesAsync(ct);

        if (outcome.Ok)
            log.LogInformation("Calendario iCal {FeedId} sincronizado: {Events} eventos, {Conflicts} choques.",
                feedId, outcome.Events, outcome.Conflicts.Count);
        else
            log.LogWarning("Calendario iCal {FeedId} sin sincronizar: {Error}", feedId, outcome.Error);

        await AlertAsync(db, feed, outcome, wasStatus, wasMessage, ct);

        return outcome;
    }

    /// <summary>
    /// Avisa por el centro de notificaciones si algo cambió.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><b>Pasó a error:</b> un aviso. Mientras siga fallando, ninguno más.</item>
    /// <item><b>Choque nuevo con una reserva propia:</b> un aviso. El mismo
    /// choque en la siguiente vuelta no vuelve a avisar.</item>
    /// <item><b>Volvió a funcionar, o funcionó por primera vez:</b> el aviso de
    /// completado, que la propiedad trae apagado salvo que lo encienda.</item>
    /// </list>
    /// </remarks>
    private async Task AlertAsync(AppDbContext db, E.IcalFeed feed, IcalSyncOutcome outcome,
        D.SyncStatus? wasStatus, string? wasMessage, CancellationToken ct)
    {
        var failedNow = !outcome.Ok && wasStatus != D.SyncStatus.Error;
        var newConflict = outcome.Ok && outcome.Conflicts.Count > 0 && feed.LastSyncError != wasMessage;
        var recovered = outcome.Ok && wasStatus != D.SyncStatus.Ok;

        if (!failedNow && !newConflict && !recovered)
            return;

        var unit = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == feed.UnitId)
            .Select(u => u.Name)
            .FirstOrDefaultAsync(ct) ?? "la unidad";

        var who = new IcalAlertFeed(feed.PropertyId, feed.Id, unit, PlatformText.Label(feed.Platform));

        if (failedNow)
            await alerts.FailedAsync(who, outcome.Error!, ct);

        if (recovered)
            await alerts.SyncedAsync(who, outcome.Events, ct);

        if (newConflict)
            await alerts.OverbookingAsync(who, outcome.Conflicts, ct);
    }

    /// <summary>
    /// Sincroniza los feeds encendidos de todas las propiedades que no se
    /// miraron desde hace <paramref name="olderThan"/>. Devuelve cuántos
    /// fueron y cuántos fallaron.
    /// </summary>
    public async Task<(int Total, int Failed)> SyncDueAsync(TimeSpan olderThan, CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow - olderThan;

        List<Guid> due;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            due = await db.IcalFeeds.IgnoreQueryFilters()
                .Where(f => f.IsActive && (f.LastSyncedAtUtc == null || f.LastSyncedAtUtc < cutoff))
                .OrderBy(f => f.LastSyncedAtUtc)
                .Select(f => f.Id)
                .ToListAsync(ct);
        }

        return await SyncManyAsync(due, ct);
    }

    /// <summary>Sincroniza los feeds indicados, uno detrás de otro.</summary>
    public async Task<(int Total, int Failed)> SyncManyAsync(IReadOnlyList<Guid> feedIds, CancellationToken ct = default)
    {
        var failed = 0;

        // Uno detrás de otro y no en paralelo: son pocas peticiones y así
        // ninguna OTA recibe una ráfaga del mismo servidor.
        foreach (var id in feedIds)
        {
            if (!(await SyncAsync(id, ct)).Ok)
                failed++;
        }

        return (feedIds.Count, failed);
    }

    /// <summary>Descarga y lee un enlace sin guardar nada: lo que dice «Probar enlace».</summary>
    public async Task<UrlProbe> ProbeAsync(string url, CancellationToken ct = default)
    {
        var parsed = await DownloadAsync(url, DateOnly.FromDateTime(DateTime.Today), ct);

        if (!parsed.Ok)
            return new UrlProbe(false, parsed.Error!, 0);

        var events = parsed.Ranges.Count;

        return new UrlProbe(true, events switch
        {
            0 => "Enlace válido · sin fechas ocupadas a partir de hoy",
            1 => "Enlace válido · 1 evento a partir de hoy",
            _ => $"Enlace válido · {events} eventos a partir de hoy"
        }, events);
    }

    /// <summary>Descarga y lee el <c>.ics</c>. Nunca lanza: un fallo es un resultado.</summary>
    private async Task<IcalParseResult> DownloadAsync(string? url, DateOnly today, CancellationToken ct)
    {
        if (IcalUrlRules.Validate(url) is { } invalid)
            return new([], invalid);

        try
        {
            using var response = await http.CreateClient(ClientName).GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);

            if (!response.IsSuccessStatusCode)
                return new([], $"El servidor del calendario respondió {(int)response.StatusCode}: revisa que el enlace siga vigente.");

            if (response.Content.Headers.ContentLength > IcalCalendar.MaxBytes)
                return new([], TooBig);

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;

            while ((read = await stream.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > IcalCalendar.MaxBytes)
                    return new([], TooBig);

                buffer.Write(chunk, 0, read);
            }

            var text = System.Text.Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);

            return IcalCalendar.Parse(text, today);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // HttpClient envuelve lo que lanza el ConnectCallback en una
            // HttpRequestException: el bloqueo llega como excepción interna.
            return new([], ex switch
            {
                HttpRequestException { InnerException: BlockedDestinationException } => "Destino no permitido: la dirección apunta a una red interna.",
                TaskCanceledException => $"El servidor del calendario no respondió en {Timeout.TotalSeconds:0} s.",
                _ => "No se pudo conectar con el servidor del calendario."
            });
        }
    }

    private const string TooBig = "El calendario pesa más de 5 MB: no parece el de una sola unidad.";

    /// <summary>Deja en la base exactamente los bloqueos que declara la OTA.</summary>
    private static async Task<IcalSyncOutcome> ReplaceBlocksAsync(
        AppDbContext db, E.IcalFeed feed, IReadOnlyList<IcalBusyRange> ranges, DateOnly today, CancellationToken ct)
    {
        var current = await db.ManualBlocks.IgnoreQueryFilters()
            .Where(m => m.IcalFeedId == feed.Id && m.EndDate > today)
            .ToListAsync(ct);

        var wanted = ranges.ToDictionary(r => (r.Uid, r.Start, r.End));

        // Igual que antes: se queda. Movido o desaparecido: se borra, y si se
        // movió entra abajo como nuevo.
        foreach (var block in current)
        {
            if (!wanted.Remove((block.ExternalUid ?? "", block.StartDate, block.EndDate)))
                db.ManualBlocks.Remove(block);
        }

        var label = PlatformText.Label(feed.Platform);

        foreach (var r in wanted.Values)
        {
            db.ManualBlocks.Add(new E.ManualBlock
            {
                Id = Guid.CreateVersion7(),
                PropertyId = feed.PropertyId,
                UnitId = feed.UnitId,
                StartDate = r.Start,
                EndDate = r.End,
                Reason = D.BlockKind.ExternalIcal,
                Notes = Trim(r.Summary.Length == 0 ? label : $"{label} · {r.Summary}", 500),

                // Lo vendido en una OTA tiene que bloquear las demás: por eso
                // sale también en el .ics que exportamos.
                ExportToIcal = true,
                CreatedByUserId = SeedIds.SystemUser,
                CreatedAtUtc = DateTime.UtcNow,
                IcalFeedId = feed.Id,
                ExternalUid = r.Uid
            });
        }

        var conflicts = await ConflictsAsync(db, feed.UnitId, ranges, ct);

        return new IcalSyncOutcome(true, ranges.Count, null, conflicts);
    }

    /// <summary>
    /// Los folios de las reservas propias que se cruzan con lo que trae la OTA.
    /// </summary>
    /// <remarks>
    /// El bloqueo se escribe igual: la OTA ya vendió esas noches, y ocultarlo
    /// no deshace la venta. Lo que hace falta es que alguien lo vea.
    /// </remarks>
    private static async Task<IReadOnlyList<string>> ConflictsAsync(
        AppDbContext db, Guid unitId, IReadOnlyList<IcalBusyRange> ranges, CancellationToken ct)
    {
        if (ranges.Count == 0)
            return [];

        var from = ranges.Min(r => r.Start);
        var to = ranges.Max(r => r.End);

        var bookings = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.UnitId == unitId && b.Status != D.BookingStatus.Cancelled && b.CheckIn < to && b.CheckOut > from)
            .Select(b => new { b.BookingCode, b.CheckIn, b.CheckOut })
            .ToListAsync(ct);

        return [.. bookings
            .Where(b => ranges.Any(r => b.CheckIn < r.End && b.CheckOut > r.Start))
            .Select(b => b.BookingCode)
            .Distinct()
            .Order(StringComparer.Ordinal)];
    }

    // ───────────────────────── Exportar ─────────────────────────

    /// <summary>
    /// El <c>.ics</c> público de una unidad, o <c>null</c> si el token no es el suyo.
    /// </summary>
    public static async Task<string?> ExportAsync(IDbContextFactory<AppDbContext> factory, Guid unitId, string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        await using var db = await factory.CreateDbContextAsync(ct);

        var unit = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == unitId && u.IcalExportToken == token)
            .Select(u => new { u.Name })
            .FirstOrDefaultAsync(ct);

        if (unit is null)
            return null;

        var ranges = await BusyRangesAsync(db.Bookings.IgnoreQueryFilters(), db.ManualBlocks.IgnoreQueryFilters(), unitId,
            DateOnly.FromDateTime(DateTime.Today), ct);

        return IcalCalendar.Write(unit.Name, ranges, DateTime.UtcNow);
    }

    /// <summary>
    /// Todas las noches ocupadas de una unidad a partir de hoy: lo que la OTA
    /// tiene que ver para no venderlas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sin tope. El recorte de antes (6 reservas y 2 bloqueos) dejaba fuera
    /// fechas ocupadas, y la OTA las habría vendido.
    /// </para>
    /// <para>
    /// Sin datos del huésped: el enlace es público para quien lo tenga, así
    /// que el resumen dice «Reservado» y el UID no lleva el folio.
    /// </para>
    /// </remarks>
    public static async Task<IReadOnlyList<IcalBusyRange>> BusyRangesAsync(
        IQueryable<E.Booking> bookingsSource, IQueryable<E.ManualBlock> blocksSource, Guid unitId, DateOnly today, CancellationToken ct)
    {
        var bookings = await bookingsSource.AsNoTracking()
            .Where(b => b.UnitId == unitId && b.Status != D.BookingStatus.Cancelled && b.CheckOut > today)
            .Select(b => new { b.Id, b.CheckIn, b.CheckOut })
            .ToListAsync(ct);

        var blocks = await blocksSource.AsNoTracking()
            .Where(m => m.UnitId == unitId && m.ExportToIcal && m.EndDate > today)
            .Select(m => new { m.Id, m.StartDate, m.EndDate })
            .ToListAsync(ct);

        return
        [
            .. bookings.Select(b => new IcalBusyRange($"booking-{b.Id:N}", b.CheckIn, b.CheckOut, "Reservado")),
            .. blocks.Select(m => new IcalBusyRange($"block-{m.Id:N}", m.StartDate, m.EndDate, "No disponible"))
        ];
    }

    private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];
}

/// <summary>Las reglas de la dirección de un calendario remoto.</summary>
public static class IcalUrlRules
{
    /// <summary>
    /// El motivo por el que no se puede usar, o <c>null</c>.
    /// </summary>
    /// <remarks>
    /// No se exige que acabe en <c>.ics</c>: el enlace de Booking.com es
    /// <c>…/v1/export?t=…</c>. Lo que dice si es un calendario es lo que
    /// devuelve, y eso lo comprueba la lectura. Que la dirección no lleve a
    /// la red interna lo comprueba el <c>ConnectCallback</c> al conectar.
    /// </remarks>
    public static string? Validate(string? url)
    {
        var trimmed = (url ?? "").Trim();

        if (trimmed.Length == 0)
            return "Hace falta la dirección del calendario.";

        if (trimmed.Length > 1000)
            return "La dirección admite 1000 caracteres como máximo.";

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return "El enlace debe ser una dirección https:// completa.";

        if (uri.UserInfo.Length > 0)
            return "La dirección no puede llevar usuario ni contraseña.";

        return null;
    }
}
