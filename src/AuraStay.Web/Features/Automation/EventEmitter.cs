using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Automation;

/// <summary>Apunta cada evento automático antes de emitirlo, para que dos pasadas no lo repitan.</summary>
public sealed class EventEmitter(IDbContextFactory<AppDbContext> dbFactory, NotificationCenterService notifications, ILogger<EventEmitter> log)
{
    /// <summary>Apunta el evento y lo emite. Si falla, borra el apunte para que salga en la próxima pasada.</summary>
    public Task<bool> EmitAsync(Guid propertyId, string eventKey, Guid sourceId, string title, string message, string? reference,
        Guid entityId, object data, DateTime now, CancellationToken ct) =>
        OnceAsync(propertyId, eventKey, sourceId, now, async () =>
        {
            await notifications.PublishAsync(propertyId, eventKey, title, message, reference, entityId, data, ct);
            return true;
        }, ct);

    /// <summary>Hace el trabajo una sola vez por evento y origen. Si falla, la próxima pasada lo repite.</summary>
    public async Task<bool> OnceAsync(Guid propertyId, string eventKey, Guid sourceId, DateTime now, Func<Task<bool>> work, CancellationToken ct)
    {
        if (!await ClaimAsync(propertyId, eventKey, sourceId, now, ct))
            return false;

        try
        {
            return await work();
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudo emitir {Event} de {Source}; se intenta en la próxima pasada.", eventKey, sourceId);
            await using var db = await dbFactory.CreateDbContextAsync(CancellationToken.None);
            await db.PublishedEvents.IgnoreQueryFilters()
                .Where(e => e.EventType == eventKey && e.SourceId == sourceId)
                .ExecuteDeleteAsync(CancellationToken.None);
            return false;
        }
    }

    /// <summary>Apunta el evento. Devuelve <c>false</c> si otra pasada ya lo tenía.</summary>
    public async Task<bool> ClaimAsync(Guid propertyId, string eventType, Guid sourceId, DateTime now, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (await db.PublishedEvents.IgnoreQueryFilters().AnyAsync(e => e.EventType == eventType && e.SourceId == sourceId, ct))
            return false;

        db.PublishedEvents.Add(new E.PublishedEvent { EventType = eventType, SourceId = sourceId, PropertyId = propertyId, PublishedAtUtc = now });

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            return false;
        }
    }
}
