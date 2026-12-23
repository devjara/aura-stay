using AuraStay.Web.Common.Security;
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
public sealed class IcalSyncService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ITenantContext _tenant;
    private readonly IcalFeedSync _sync;
    private readonly IEditGuard _guard;
    private readonly ILogger<IcalSyncService> _log;

    public IcalSyncService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IcalFeedSync sync, IEditGuard guard, ILogger<IcalSyncService> log)
    {
        _dbFactory = dbFactory;
        _tenant = tenant;
        _sync = sync;
        _guard = guard;
        _log = log;
    }

    /// <summary>Cada cuánto se sincroniza sola, según el alcance V1.</summary>
    public const int AutoSyncMinutes = 15;

    /// <summary>Los feeds con el nombre y la categoría de su unidad resueltos.</summary>
    public async Task<IReadOnlyList<FeedRow>> FeedsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await (from f in db.IcalFeeds.AsNoTracking()
               join u in db.Units.AsNoTracking() on f.UnitId equals u.Id
               join c in db.UnitCategories.AsNoTracking() on u.UnitCategoryId equals c.Id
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
    }

    /// <summary>
    /// Las unidades vendibles, para los desplegables y la pestaña de exportación.
    /// </summary>
    public async Task<IReadOnlyList<ExportRow>> UnitsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await (from u in db.Units.AsNoTracking()
               join c in db.UnitCategories.AsNoTracking() on u.UnitCategoryId equals c.Id
               where u.Status != D.UnitStatus.Inactive
               orderby u.Name
               select new ExportRow(u.Id, u.Name, c.Name, u.IcalExportToken))
            .ToListAsync(ct);
    }

    public async Task<IcalKpis> KpisAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var feeds = await FeedsAsync(ct);
        var units = await UnitsAsync(ct);

        var active = feeds.Where(f => f.IsActive).ToList();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var until = today.AddDays(IcalKpis.LookaheadDays);
        var blocks = await db.ManualBlocks.AsNoTracking()
            .Where(m => m.Reason == D.BlockKind.ExternalIcal && m.EndDate > today)
            .Select(m => new { m.UnitId, m.StartDate, m.EndDate })
            .ToListAsync(ct);
        var ahead = blocks
            .Select(b => (b.UnitId, Nights: IcalKpis.NightsWithin(b.StartDate, b.EndDate, today, until)))
            .Where(b => b.Nights > 0)
            .ToList();
        var externalBlocks = blocks.Count;

        return new IcalKpis(
            ActiveFeeds: active.Count,

            CoveredUnits: active.Select(f => f.UnitId).Distinct().Count(),
            TotalUnits: units.Count,
            HealthyFeeds: feeds.Count(f => f.Health == FeedHealth.Healthy),
            FailingFeeds: feeds.Count(f => f.Health == FeedHealth.Failing),

            LastSyncUtc: feeds.Max(f => f.LastSyncedAtUtc),
            ExternalBlocks: externalBlocks)
        {
            ExternalNightsAhead = ahead.Sum(b => b.Nights),
            ExternalUnitsAhead = ahead.Select(b => b.UnitId).Distinct().Count()
        };
    }

    /// <summary>
    /// Da de alta o actualiza un feed.
    /// </summary>
    public async Task<string?> SaveAsync(FeedDraft draft, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var url = (draft.Url ?? "").Trim();

        if (IcalUrlRules.Validate(url) is { } invalid)
            return invalid;

        var clash = await db.IcalFeeds
            .AnyAsync(f => f.UnitId == draft.UnitId
                        && f.Platform == draft.Platform
                        && f.Id != (draft.Id ?? Guid.Empty), ct);

        if (clash)
            return $"Esa unidad ya tiene un calendario de {PlatformText.Label(draft.Platform)} conectado.";

        if (draft.Id is { } id)
        {
            var feed = await db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

            if (feed is null)
                return "Ese calendario ya no existe.";

            if (!string.Equals(feed.ImportUrl, url, StringComparison.Ordinal) || feed.UnitId != draft.UnitId)
            {
                feed.LastSyncedAtUtc = null;
                feed.LastSyncStatus = null;
                feed.LastSyncError = null;
                feed.LastEventCount = 0;

                await DetachBlocksAsync(db, feed.Id, ct);
            }

            feed.UnitId = draft.UnitId;
            feed.Platform = draft.Platform;
            feed.ImportUrl = url;
            feed.IsActive = draft.IsActive;
        }
        else
        {
            db.IcalFeeds.Add(new E.IcalFeed
            {
                Id = Guid.NewGuid(),
                PropertyId = await PropertyIdAsync(db, ct),
                UnitId = draft.UnitId,
                Platform = draft.Platform,
                ImportUrl = url,
                IsActive = draft.IsActive,

                ExportToken = NewToken()
            });
        }

        await db.SaveChangesAsync(ct);

        return null;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var feed = await db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

        if (feed is null)
            return;

        await DetachBlocksAsync(db, feed.Id, ct);
        db.IcalFeeds.Remove(feed);

        await db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(Guid id, bool active, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var feed = await db.IcalFeeds.FirstOrDefaultAsync(f => f.Id == id, ct);

        if (feed is null)
            return;

        feed.IsActive = active;

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Sincroniza un feed de la propiedad y devuelve cómo le fue.</summary>
    public async Task<IcalSyncOutcome> SyncAsync(Guid id, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (!await db.IcalFeeds.AnyAsync(f => f.Id == id, ct))
            return IcalSyncOutcome.Failed("Ese calendario ya no existe.");

        return await _sync.SyncAsync(id, ct);
    }

    /// <summary>
    /// Sincroniza todos los feeds encendidos. Devuelve cuántos fueron y cuántos fallaron.
    /// </summary>
    public async Task<(int Total, int Failed)> SyncAllAsync(CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await _sync.SyncManyAsync(await db.IcalFeeds.Where(f => f.IsActive).Select(f => f.Id).ToListAsync(ct), ct);
    }

    /// <summary>Prueba un enlace antes de guardarlo.</summary>
    public Task<UrlProbe> ProbeAsync(string url, CancellationToken ct = default) => _sync.ProbeAsync(url, ct);

    /// <summary>Reintenta solo los que fallaron.</summary>
    public async Task<(int Total, int Failed)> RetryFailedAsync(CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await _sync.SyncManyAsync(await db.IcalFeeds
            .Where(f => f.IsActive && f.LastSyncStatus == D.SyncStatus.Error)
            .Select(f => f.Id)
            .ToListAsync(ct), ct);
    }

    /// <summary>
    /// Suelta los bloqueos de un feed que se borra o cambia de enlace.
    /// </summary>
    private async Task DetachBlocksAsync(AppDbContext db, Guid feedId, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var blocks = await db.ManualBlocks.Where(m => m.IcalFeedId == feedId).ToListAsync(ct);

        foreach (var block in blocks)
        {
            if (block.EndDate > today)
                db.ManualBlocks.Remove(block);
            else
                block.IcalFeedId = null;
        }
    }

    /// <summary>
    /// Devuelve el token de la unidad, creándolo la primera vez que se pide.
    /// </summary>
    public async Task<string?> EnsureTokenAsync(Guid unitId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var unit = await db.Units.FirstOrDefaultAsync(u => u.Id == unitId, ct);

        if (unit is null)
            return null;

        if (unit.IcalExportToken is { Length: > 0 })
            return unit.IcalExportToken;

        await _guard.RequireAsync(ModuleAccess.Ical);
        unit.IcalExportToken = NewToken();

        await db.SaveChangesAsync(ct);

        return unit.IcalExportToken;
    }

    /// <summary>
    /// Cambia el token por uno nuevo, invalidando el enlace anterior.
    /// </summary>
    public async Task<string?> RegenerateTokenAsync(Guid unitId, CancellationToken ct = default)
    {
        await _guard.RequireAsync(ModuleAccess.Ical);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var unit = await db.Units.FirstOrDefaultAsync(u => u.Id == unitId, ct);

        if (unit is null)
            return null;

        unit.IcalExportToken = NewToken();

        await db.SaveChangesAsync(ct);

        _log.LogInformation("Token iCal regenerado para la unidad {UnitId}.", unitId);

        return unit.IcalExportToken;
    }

    /// <summary>
    /// El <c>.ics</c> que recibe la OTA, tal cual.
    /// </summary>
    public async Task<string> PreviewAsync(Guid unitId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var unit = await db.Units.AsNoTracking()
            .Where(u => u.Id == unitId)
            .Select(u => new { u.Name })
            .FirstOrDefaultAsync(ct);

        if (unit is null)
            return "";

        var ranges = await IcalFeedSync.BusyRangesAsync(db.Bookings, db.ManualBlocks, unitId,
            DateOnly.FromDateTime(DateTime.Today), ct);

        return IcalCalendar.Write(unit.Name, ranges, DateTime.UtcNow).Replace("\r\n", "\n");
    }

    /// <summary>
    /// Token de 32 caracteres hexadecimales, de un generador criptográfico.
    /// </summary>
    private static string NewToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    /// <summary>
    /// La propiedad en la que se escribe.
    /// </summary>
    private async Task<Guid> PropertyIdAsync(AppDbContext db, CancellationToken ct)
    {
        if (_tenant.PropertyId is { } mine)
            return mine;

        return await db.Properties.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => p.Id)
            .FirstAsync(ct);
    }
}
