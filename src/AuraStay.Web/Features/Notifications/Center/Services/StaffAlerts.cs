using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Live;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>Lo que un módulo cuenta al equipo por el centro de notificaciones.</summary>
public sealed record StaffAlert(string EventKey, string Title, string Message, string? Code, Guid? RelatedId, object Data,
    Guid? TargetUserId = null, bool Repeats = false);

/// <summary>Por donde los módulos avisan al equipo de algo que pasó.</summary>
public interface IStaffAlerts
{
    /// <summary>Emite el aviso. Un fallo se registra y no tumba la operación que lo origina.</summary>
    Task RaiseAsync(Guid propertyId, StaffAlert alert, CancellationToken ct = default);
}

/// <summary>
/// Avisa por los canales que tenga encendidos la propiedad, sin repetir un aviso igual que nadie ha leído, salvo los que se repiten porque cada uno es algo nuevo.
/// </summary>
public sealed class StaffAlerts(IDbContextFactory<AppDbContext> dbFactory, NotificationCenterService notifications,
    LiveFeed live, ILogger<StaffAlerts> log) : IStaffAlerts
{
    public async Task RaiseAsync(Guid propertyId, StaffAlert alert, CancellationToken ct = default)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);

            if (!alert.Repeats && await db.Notifications.IgnoreQueryFilters().AnyAsync(n =>
                    n.PropertyId == propertyId && n.Channel == NotifyChannel.InApp && n.EventType == alert.EventKey
                    && n.RelatedEntityId == alert.RelatedId && n.Title == alert.Title && n.ReadAtUtc == null, ct))
                return;

            await notifications.PublishAsync(propertyId, alert.EventKey, alert.Title, alert.Message, alert.Code, alert.RelatedId, alert.Data, ct, alert.TargetUserId);
            live.Publish(propertyId, LiveFeed.Alerts);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogError(ex, "No se pudo avisar de {Event} para el registro {RelatedId}.", alert.EventKey, alert.RelatedId);
        }
    }
}
