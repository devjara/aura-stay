using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Models;

public enum CareCategory { Food, Spa, Assistance, Maintenance }
public enum CareChannel { Portal, Phone }
/// <summary>
/// En qué va un pedido, como lo enseña la pantalla.
/// </summary>
public enum CareState { Received, InProgress, Delivered, Cancelled, Reversed }
public enum CareBilling { Room, OnDelivery, Free }
public enum CareMessageKind { Guest, Staff, Internal, Phone, Order, System }

public sealed record InHouseStay(Guid Id, string Unit, string Guest, string BookingCode,
    DateOnly Arrival, DateOnly Departure, DateTimeOffset CheckoutAt, string Pin, bool CheckedIn = true)
{
    /// <summary>
    /// Si el PIN de la estancia vale todavía.
    /// </summary>
    public bool HasAccess(DateTimeOffset now) => CheckedIn && now < CheckoutAt;

    /// <summary>
    /// La hora de salida ya pasó y aún no se hizo el check-out.
    /// </summary>
    public bool IsOverdue(DateTimeOffset now) => CheckedIn && now >= CheckoutAt;
}
public sealed record CareCatalogItem(string Key, string Name, decimal Price, CareCategory Category, string Area, string Source);
public sealed record CareOrderLine(string CatalogKey, string Name, decimal UnitPrice, int Quantity, CareCategory Category, string Area)
{
    public decimal Total => UnitPrice * Quantity;
}
public sealed record CareMessageRow(Guid Id, Guid StayId, DateTimeOffset At, CareMessageKind Kind,
    string Text, Guid? OrderId = null, bool Read = true);
public sealed record CareOrderRow(Guid Id, string Code, Guid StayId, DateTimeOffset CreatedAt,
    CareChannel Channel, CareBilling Billing, IReadOnlyList<CareOrderLine> Lines, string Notes,
    DateTimeOffset? ScheduledAt = null, CareState State = CareState.Received,
    DateTimeOffset? DeliveredAt = null, string? ChargeReference = null,
    Guid? PaymentId = null, string? CancelReason = null,
    DateTimeOffset? ReversedAt = null, string? ReverseReason = null, Guid? RefundPaymentId = null)
{
    public decimal Total => Lines.Sum(x => x.Total);
    public bool Active => State is CareState.Received or CareState.InProgress;
    public string Summary => string.Join(" · ", Lines.Select(x => $"{x.Quantity}× {x.Name}"));
    public string Areas => string.Join(" · ", Lines.Select(x => x.Area).Distinct());
}
public sealed record CareChargeRow(Guid OrderId, Guid StayId, decimal Amount, DateTimeOffset At, string Reference);

/// <summary>
/// Cómo se recibió el dinero de un pedido que se cobra al entregar.
/// </summary>
public sealed record CareCollection(PaymentProvider Method, string? Reference);

/// <summary>
/// Lo que quedó escrito al entregar un pedido.
/// </summary>
public sealed record CareDelivery(CareOrderRow Order, decimal Charged, string? ChargeReference, Guid? PaymentId);
public sealed record CareConversation(InHouseStay Stay, IReadOnlyList<CareMessageRow> Messages, int Unread, bool HasActiveOrder)
{
    public CareMessageRow? LastMessage => Messages.LastOrDefault();
}
public sealed record CareKpis(int UnreadConversations, int ActiveOrders, int ResponseMinutes, decimal RoomCharges);
public sealed record CareSnapshot(IReadOnlyList<CareConversation> Conversations, IReadOnlyList<CareOrderRow> Orders,
    IReadOnlyList<CareCatalogItem> Catalog, IReadOnlyList<CareChargeRow> Charges, CareKpis Kpis);
public sealed record CareSendRequest(string Text, bool Internal);
public sealed record CarePortalRequest(Guid StayId, string Pin, string Text);
public sealed record CareQuantity(string CatalogKey, int Quantity);
public sealed record CareOrderDraft
{
    public Guid StayId { get; set; }
    public CareChannel Channel { get; set; } = CareChannel.Phone;
    public CareBilling Billing { get; set; } = CareBilling.Room;
    public Dictionary<string, int> Quantities { get; set; } = [];
    public string Notes { get; set; } = "";
    public bool Scheduled { get; set; }
    public DateTime? ScheduledAt { get; set; }
}
public sealed record CareFilter
{
    public string Search { get; set; } = "";
    public string Category { get; set; } = "";
    public string Channel { get; set; } = "";
    public string State { get; set; } = "active";
    public bool Matches(CareOrderRow order, InHouseStay? stay) =>
        (Category.Length == 0 || order.Lines.Any(x => x.Category.ToString() == Category)) &&
        (Channel.Length == 0 || order.Channel.ToString() == Channel) &&
        (State.Length == 0 || (State == "active" ? order.Active : order.State.ToString() == State)) &&
        $"{order.Code} {stay?.Unit} {stay?.Guest} {stay?.BookingCode} {order.Summary}".Contains(Search, StringComparison.OrdinalIgnoreCase);
}

public static class CareLabels
{
    public static string Category(CareCategory value) => value switch { CareCategory.Food => "Alimentos", CareCategory.Spa => "Spa / Extras", CareCategory.Assistance => "Asistencia", _ => "Mantenimiento" };
    public static string CategoryColor(CareCategory value) => value switch { CareCategory.Food => "primary", CareCategory.Spa => "purple", CareCategory.Assistance => "info", _ => "warning" };
    public static string State(CareState value) => value switch { CareState.Received => "Recibida", CareState.InProgress => "En proceso", CareState.Delivered => "Entregada", CareState.Reversed => "Anulada", _ => "Cancelada" };
    public static string StateColor(CareState value) => value switch { CareState.Received => "warning", CareState.InProgress => "info", CareState.Delivered => "success", CareState.Reversed => "danger", _ => "dark" };
    public static string Billing(CareBilling value) => value switch { CareBilling.Room => "Cargo a estancia", CareBilling.OnDelivery => "Cobrar al entregar", _ => "Sin costo" };
    public static string Channel(CareChannel value) => value == CareChannel.Portal ? "Portal PIN" : "Teléfono";
    public static string Relative(DateTimeOffset value)
    {
        var minutes = Math.Max(0, (int)(DateTimeOffset.Now - value).TotalMinutes);
        return minutes == 0 ? "Ahora" : minutes < 60 ? $"Hace {minutes} min" : minutes < 1440 ? $"Hace {minutes / 60} h" : value.ToLocalTime().ToString("dd/MM HH:mm");
    }
}
