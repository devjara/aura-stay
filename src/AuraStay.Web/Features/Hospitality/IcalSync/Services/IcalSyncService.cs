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
/// Sincronización iCal de la propiedad activa, contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// <b>El aislamiento no está aquí.</b> <c>core.IcalFeeds</c> y <c>core.Units</c>
/// llevan filtro global por propiedad en <see cref="AppDbContext"/>, así que
/// ninguna lectura de este archivo nombra <c>PropertyId</c>. Al escribir sí
/// hace falta, y sale de <see cref="ITenantContext"/>.
/// </para>
/// <para>
/// <b>La red está en <see cref="IcalFeedSync"/>.</b> Este servicio decide qué
/// feeds son de la propiedad (por el filtro) y le pasa sus ids; aquella
/// descarga el <c>.ics</c> y deja los bloqueos <see cref="D.BlockKind.ExternalIcal"/>.
/// Es la misma que usa el trabajo en segundo plano cada
/// <see cref="AutoSyncMinutes"/> minutos.
/// </para>
/// </remarks>
public sealed class IcalSyncService
{
    private readonly AppDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IcalFeedSync _sync;
    private readonly ILogger<IcalSyncService> _log;

    public IcalSyncService(AppDbContext db, ITenantContext tenant, IcalFeedSync sync, ILogger<IcalSyncService> log)
    {
        _db = db;
        _tenant = tenant;
        _sync = sync;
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
        var today = DateOnly.FromDateTime(DateTime.Today);

        // Los bloqueos que de verdad están en la base, y no lo que declararon
        // los feeds: un feed pausado conserva los suyos, y siguen bloqueando.
        var externalBlocks = await _db.ManualBlocks.AsNoTracking()
            .CountAsync(m => m.Reason == D.BlockKind.ExternalIcal && m.EndDate > today, ct);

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
            ExternalBlocks: externalBlocks);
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

        if (IcalUrlRules.Validate(url) is { } invalid)
            return invalid;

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
            // Lo mismo con los bloqueos que trajo: eran de otro enlace o de
            // otra unidad, y la siguiente vuelta traerá los buenos.
            if (!string.Equals(feed.ImportUrl, url, StringComparison.Ordinal) || feed.UnitId != draft.UnitId)
            {
                feed.LastSyncedAtUtc = null;
                feed.LastSyncStatus = null;
                feed.LastSyncError = null;
                feed.LastEventCount = 0;

                await DetachBlocksAsync(feed.Id, ct);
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
        await DetachBlocksAsync(feed.Id, ct);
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

    // ───────────────────────── Sincronización ─────────────────────────

    /// <summary>Sincroniza un feed de la propiedad y devuelve cómo le fue.</summary>
    public async Task<IcalSyncOutcome> SyncAsync(Guid id, CancellationToken ct = default)
    {
        // El filtro global dice si el feed es de esta propiedad: el de otra
        // no existe para quien pulsa el botón.
        if (!await _db.IcalFeeds.AnyAsync(f => f.Id == id, ct))
            return IcalSyncOutcome.Failed("Ese calendario ya no existe.");

        return await _sync.SyncAsync(id, ct);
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
        await _sync.SyncManyAsync(await _db.IcalFeeds.Where(f => f.IsActive).Select(f => f.Id).ToListAsync(ct), ct);

    /// <summary>Prueba un enlace antes de guardarlo.</summary>
    public Task<UrlProbe> ProbeAsync(string url, CancellationToken ct = default) => _sync.ProbeAsync(url, ct);

    /// <summary>Reintenta solo los que fallaron.</summary>
    public async Task<(int Total, int Failed)> RetryFailedAsync(CancellationToken ct = default) =>
        await _sync.SyncManyAsync(await _db.IcalFeeds
            .Where(f => f.IsActive && f.LastSyncStatus == D.SyncStatus.Error)
            .Select(f => f.Id)
            .ToListAsync(ct), ct);

    /// <summary>
    /// Suelta los bloqueos de un feed que se borra o cambia de enlace.
    /// </summary>
    /// <remarks>
    /// Los que aún no terminaron se borran: nadie los volverá a declarar. Los
    /// pasados se quedan como historia de ocupación, ya sin feed.
    /// </remarks>
    private async Task DetachBlocksAsync(Guid feedId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var blocks = await _db.ManualBlocks.Where(m => m.IcalFeedId == feedId).ToListAsync(ct);

        foreach (var block in blocks)
        {
            if (block.EndDate > today)
                _db.ManualBlocks.Remove(block);
            else
                block.IcalFeedId = null;
        }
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
    /// El <c>.ics</c> que recibe la OTA, tal cual.
    /// </summary>
    /// <remarks>
    /// Sale del mismo armado que la ruta pública: la vista previa enseña lo
    /// que la OTA ve de verdad, no un texto de adorno.
    /// </remarks>
    public async Task<string> PreviewAsync(Guid unitId, CancellationToken ct = default)
    {
        var unit = await _db.Units.AsNoTracking()
            .Where(u => u.Id == unitId)
            .Select(u => new { u.Name })
            .FirstOrDefaultAsync(ct);

        if (unit is null)
            return "";

        var ranges = await IcalFeedSync.BusyRangesAsync(_db.Bookings, _db.ManualBlocks, unitId,
            DateOnly.FromDateTime(DateTime.Today), ct);

        // Sin CRLF en pantalla: el modal lo pinta en un <pre>.
        return IcalCalendar.Write(unit.Name, ranges, DateTime.UtcNow).Replace("\r\n", "\n");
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
