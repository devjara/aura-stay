using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Services;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// Qué avisos ve cada quien en la campana: los de las pantallas que puede abrir.
/// </summary>
public static class AlertScope
{
    /// <summary>
    /// Los eventos que la persona puede ver, o <c>null</c> si ve el centro de notificaciones completo. El pedido asignado le llega a su responsable tenga el perfil que tenga.
    /// </summary>
    public static string[]? EventsFor(UserGrants grants)
    {
        if (grants.Allows(ModuleAccess.Notifications, AccessLevel.View))
            return null;

        var events = NotificationCatalog.Events
            .Select(e => e.Key)
            .Where(key => (key == GuestCareAlerts.AssignedEvent && grants.Modules.Count > 0) || grants.Allows(StaffEmailRules.ModuleOf(key), AccessLevel.View))
            .ToList();

        if (events.Contains(GuestCareAlerts.ServiceEvent))
            events.Remove(HousekeepingOrders.Event);

        return [.. events];
    }

    /// <summary>Lo que no suena en la campana de quien ve el centro completo: las comandas, si no trabaja con Cocina.</summary>
    public static string[] SkippedFor(UserGrants grants) =>
        grants.Allows(ModuleAccess.Kitchen, AccessLevel.View) ? [] : [TableAlerts.OrderSent];

    /// <summary>Si el aviso abre una pantalla de quien lo lee. Un responsable sin Atención al huésped tiene lo necesario en el texto.</summary>
    public static bool CanOpen(string eventKey, IReadOnlyCollection<string>? events) =>
        eventKey != GuestCareAlerts.AssignedEvent || HearsGuests(events);

    /// <summary>Si la campana se pone al día con lo que hace el huésped.</summary>
    public static bool HearsGuests(IReadOnlyCollection<string>? events) =>
        events is null || events.Contains(GuestCareAlerts.ServiceEvent);

    /// <summary>A dónde lleva «Ver todos», o <c>null</c> si la persona no tiene una pantalla que los reúna.</summary>
    public static string? AllLink(IReadOnlyCollection<string>? events) =>
        events is null ? "/notifications" : HearsGuests(events) ? "/services/guest-care" : null;

    /// <summary>Qué dice la campana cuando está vacía.</summary>
    public static string EmptyText(IReadOnlyCollection<string>? events) =>
        events is null ? "Aquí entran los mensajes y pedidos del huésped, y lo que avisen los demás módulos."
        : HearsGuests(events) ? "Aquí entran los mensajes y los servicios que piden los huéspedes, y los avisos de tus pantallas."
        : "Aquí entran los avisos de las pantallas que usas.";
}
