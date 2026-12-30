using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Escribe en el centro de notificaciones lo que el huésped pide desde el
/// portal, para que la campana del panel se entere. Cada aviso abre su propio contexto.
/// </summary>
public sealed class GuestCareAlertService(
    IDbContextFactory<AppDbContext> dbFactory,
    NotificationCenterService notifications,
    IStaffAlerts staff,
    ILogger<GuestCareAlertService> log)
{
    /// <summary>
    /// Avisa de un mensaje nuevo del huésped.
    /// </summary>
    public Task<bool> GuestMessageAsync(Guid propertyId, Guid bookingId, CancellationToken ct = default) =>
        PublishAsync(propertyId, bookingId, GuestCareAlerts.MessageEvent, null, skipIfUnread: true, ct);

    /// <summary>
    /// Avisa de un servicio pedido desde el portal.
    /// </summary>
    public Task<bool> ServiceRequestedAsync(Guid propertyId, Guid bookingId, string orderCode, CancellationToken ct = default) =>
        PublishAsync(propertyId, bookingId, GuestCareAlerts.ServiceEvent, orderCode, skipIfUnread: false, ct);

    /// <summary>
    /// Avisa a Housekeeping de lo que le toca de un pedido, lo haya hecho el huésped o recepción.
    /// </summary>
    public Task HousekeepingRequestedAsync(Guid propertyId, string unit, CareOrderRow order, CancellationToken ct = default) =>
        HousekeepingOrders.AlertFor(order, unit) is { } alert ? staff.RaiseAsync(propertyId, alert, ct) : Task.CompletedTask;

    /// <summary>
    /// Avisa a cada responsable de lo que le toca de un pedido.
    /// </summary>
    public async Task AssignedAsync(Guid propertyId, string unit, CareOrderRow order, Guid? assignedBy, CancellationToken ct = default)
    {
        foreach (var alert in CareAssignment.AlertsFor(order, unit, assignedBy))
            await staff.RaiseAsync(propertyId, alert, ct);
    }

    private async Task<bool> PublishAsync(Guid propertyId, Guid bookingId, string eventKey, string? orderCode, bool skipIfUnread, CancellationToken ct)
    {
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(ct);

            if (skipIfUnread && await db.Notifications.IgnoreQueryFilters().AnyAsync(n =>
                    n.PropertyId == propertyId && n.RelatedEntityId == bookingId
                    && n.EventType == eventKey && n.Channel == NotifyChannel.InApp && n.ReadAtUtc == null, ct))
                return false;

            var stay = await db.Bookings.IgnoreQueryFilters()
                .Where(b => b.Id == bookingId && b.PropertyId == propertyId)
                .Select(b => new { b.BookingCode, Unit = b.Unit!.Name })
                .FirstOrDefaultAsync(ct);

            if (stay is null)
            {
                log.LogWarning("No se pudo avisar de {Event}: la reserva {BookingId} no existe en la propiedad {PropertyId}.",
                    eventKey, bookingId, propertyId);
                return false;
            }

            await notifications.PublishAsync(propertyId, eventKey,
                GuestCareAlerts.Title(eventKey, stay.Unit),
                GuestCareAlerts.Body(eventKey, stay.Unit, stay.BookingCode),
                orderCode ?? stay.BookingCode,
                bookingId,
                new { bookingCode = stay.BookingCode, unit = stay.Unit, orderCode },
                ct);

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "No se pudo registrar el aviso {Event} de la reserva {BookingId}.", eventKey, bookingId);
            return false;
        }
    }
}
