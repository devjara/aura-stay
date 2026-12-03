using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Escribe en el centro de notificaciones lo que el huésped pide desde el
/// portal, para que la campana del panel se entere.
/// </summary>
/// <remarks>
/// <para>
/// <b>Se escribe antes de avisar por el repartidor.</b> Así la campana, que
/// relee de la base cuando recibe el aviso, ya encuentra la fila. Al revés
/// habría carrera y el contador llegaría tarde.
/// </para>
/// <para>
/// <b>Un fallo aquí no puede tumbar el mensaje del huésped</b>, que ya está
/// guardado: se registra en el log y el chat sigue. La campana se pondría al
/// día en su siguiente lectura.
/// </para>
/// <para>
/// La propiedad la dice quien llama, porque el portal del huésped corre en un
/// circuito anónimo y no tiene sesión de personal con la que filtrar.
/// </para>
/// </remarks>
public sealed class GuestCareAlertService(
    AppDbContext db,
    NotificationCenterService notifications,
    ILogger<GuestCareAlertService> log)
{
    /// <summary>
    /// Avisa de un mensaje nuevo del huésped.
    /// </summary>
    /// <remarks>
    /// <b>Un aviso sin leer por conversación.</b> Diez mensajes seguidos del
    /// mismo huésped no llenan la campana de diez filas: mientras el personal
    /// no haya leído el primero, los demás no agregan nada que no diga ya. El
    /// sonido sí vuelve a sonar, porque eso lo decide la pantalla.
    /// </remarks>
    public Task<bool> GuestMessageAsync(Guid propertyId, Guid bookingId, CancellationToken ct = default) =>
        PublishAsync(propertyId, bookingId, GuestCareAlerts.MessageEvent, null, skipIfUnread: true, ct);

    /// <summary>
    /// Avisa de un servicio pedido desde el portal.
    /// </summary>
    /// <remarks>
    /// Cada pedido avisa, aunque haya otro sin leer: son cosas distintas que
    /// atender, y el folio del pedido va en el aviso.
    /// </remarks>
    public Task<bool> ServiceRequestedAsync(Guid propertyId, Guid bookingId, string orderCode, CancellationToken ct = default) =>
        PublishAsync(propertyId, bookingId, GuestCareAlerts.ServiceEvent, orderCode, skipIfUnread: false, ct);

    private async Task<bool> PublishAsync(Guid propertyId, Guid bookingId, string eventKey, string? orderCode, bool skipIfUnread, CancellationToken ct)
    {
        try
        {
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
            // El mensaje del huésped ya está guardado. Perder su aviso al
            // personal es malo, pero perder el mensaje sería peor.
            log.LogError(ex, "No se pudo registrar el aviso {Event} de la reserva {BookingId}.", eventKey, bookingId);
            return false;
        }
    }
}
