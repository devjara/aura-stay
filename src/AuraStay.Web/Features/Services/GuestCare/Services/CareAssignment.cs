using System.Globalization;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Lo que se le dice a quien se hace cargo de una parte de un pedido.
/// </summary>
public static class CareAssignment
{
    /// <summary>Un aviso por responsable, con lo suyo. Quien se asigna a sí mismo no se avisa.</summary>
    public static IReadOnlyList<StaffAlert> AlertsFor(CareOrderRow order, string unit, Guid? assignedBy) =>
    [
        .. order.Lines
            .Where(l => l.AssignedToUserId is { } person && person != assignedBy)
            .GroupBy(l => l.AssignedToUserId!.Value)
            .Select(g =>
            {
                var items = Items(g);
                var notes = order.Notes.Length > 0 ? $" Indicaciones: {order.Notes}" : "";

                return new StaffAlert(GuestCareAlerts.AssignedEvent, $"Te toca un pedido · {unit}", $"{items}.{When(order)}{notes}", order.Code, order.StayId,
                    new { orderCode = order.Code, unit, area = string.Join(" · ", g.Select(l => l.Area).Distinct()), items }, g.Key, Repeats: true);
            })
    ];

    /// <summary>«2× Toallas · 1× Almohada».</summary>
    public static string Items(IEnumerable<CareOrderLine> lines) => string.Join(" · ", lines.Select(l => $"{l.Quantity}× {l.Name}"));

    /// <summary>« Para el 30/12 a las 16:00.», o nada si es para ahora.</summary>
    public static string When(CareOrderRow order) => order.ScheduledAt is { } at
        ? $" Para el {at.ToLocalTime().ToString("dd/MM 'a las' HH:mm", CultureInfo.InvariantCulture)}."
        : "";
}
