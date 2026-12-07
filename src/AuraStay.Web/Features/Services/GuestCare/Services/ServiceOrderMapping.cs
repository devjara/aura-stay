using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Services.GuestCare.Models;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// La fila de <c>ops.ServiceOrders</c> y el modelo que pintan las pantallas.
/// </summary>
public static class ServiceOrderMapping
{
    public static CareOrderRow ToRow(E.ServiceOrder order) => new(
        order.Id,
        order.Code,
        order.BookingId,
        Utc(order.CreatedAtUtc),
        ToView(order.Channel),
        ToView(order.Billing),
        [.. order.Lines.OrderBy(x => x.Name).Select(ToLine)],
        order.Notes,
        order.ScheduledAtUtc is { } scheduled ? Utc(scheduled) : null,
        ToView(order.State),
        order.DeliveredAtUtc is { } delivered ? Utc(delivered) : null,
        order.ChargeReference,
        order.PaymentId,
        order.CancelReason,
        order.ReversedAtUtc is { } reversed ? Utc(reversed) : null,
        order.ReverseReason,
        order.RefundPaymentId);

    public static CareOrderLine ToLine(E.ServiceOrderLine line) =>
        new(line.CatalogKey, line.Name, line.UnitPrice, line.Quantity, ToView(line.Category), line.Area);

    public static CareState ToView(ServiceOrderState value) => value switch
    {
        ServiceOrderState.Received => CareState.Received,
        ServiceOrderState.InProgress => CareState.InProgress,
        ServiceOrderState.Delivered => CareState.Delivered,
        ServiceOrderState.Reversed => CareState.Reversed,
        _ => CareState.Cancelled
    };

    public static CareChannel ToView(ServiceOrderChannel value) =>
        value == ServiceOrderChannel.Portal ? CareChannel.Portal : CareChannel.Phone;

    public static CareBilling ToView(ServiceOrderBilling value) => value switch
    {
        ServiceOrderBilling.Room => CareBilling.Room,
        ServiceOrderBilling.OnDelivery => CareBilling.OnDelivery,
        _ => CareBilling.Free
    };

    public static CareCategory ToView(ServiceCategory value) => value switch
    {
        ServiceCategory.Food => CareCategory.Food,
        ServiceCategory.Spa => CareCategory.Spa,
        ServiceCategory.Assistance => CareCategory.Assistance,
        _ => CareCategory.Maintenance
    };

    public static ServiceCategory ToDomain(CareCategory value) => value switch
    {
        CareCategory.Food => ServiceCategory.Food,
        CareCategory.Spa => ServiceCategory.Spa,
        CareCategory.Assistance => ServiceCategory.Assistance,
        _ => ServiceCategory.Maintenance
    };

    public static ServiceOrderChannel ToDomain(CareChannel value) =>
        value == CareChannel.Portal ? ServiceOrderChannel.Portal : ServiceOrderChannel.Phone;

    private static DateTimeOffset Utc(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
