using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Models;

public enum CareCategory { Food, Spa, Assistance, Maintenance }
public enum CareChannel { Portal, Phone }
/// <summary>
/// En qué va un pedido, como lo enseña la pantalla.
/// </summary>
/// <remarks>
/// <c>Reversed</c>: se entregó, se cargó y después se anuló con reembolso.
/// No es una cancelación —el servicio sí se dio— y no debe pintarse como tal.
/// </remarks>
public enum CareState { Received, InProgress, Delivered, Cancelled, Reversed }
public enum CareBilling { Room, OnDelivery, Free }
public enum CareMessageKind { Guest, Staff, Internal, Phone, Order, System }

public sealed record InHouseStay(Guid Id, string Unit, string Guest, string BookingCode,
    DateOnly Arrival, DateOnly Departure, DateTimeOffset CheckoutAt, string Pin, bool CheckedIn = true)
{
    /// <summary>
    /// Si el PIN de la estancia vale todavía.
    /// </summary>
    /// <remarks>
    /// Caduca con el check-out o al llegar la hora de salida, lo que ocurra
    /// antes: quien se fue sin pasar por recepción no conserva el acceso. Para
    /// dar más tiempo se amplía la hora de salida de la reserva.
    /// </remarks>
    public bool HasAccess(DateTimeOffset now) => CheckedIn && now < CheckoutAt;

    /// <summary>
    /// La hora de salida ya pasó y aún no se hizo el check-out.
    /// </summary>
    /// <remarks>
    /// <b>Sale de la bandeja del panel igual que si hubiera hecho el
    /// check-out</b>, porque su portal ya cerró: dejarla visible permitiría
    /// contestar a un huésped que ya no puede leer la respuesta. Lo que quede
    /// pendiente —un pedido sin entregar— sí se puede cerrar. Para seguir
    /// atendiéndola se amplía la hora de salida en la reserva.
    /// </remarks>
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
/// <remarks>
/// <para>
/// Solo las tres formas que se cobran en recepción. Stripe y Mercado Pago no
/// entran: esos llegan por webhook y no los teclea nadie.
/// </para>
/// <para>
/// Entregar <b>sin</b> esto es válido y es lo que hace la pantalla hoy: el
/// importe queda cargado al folio y se liquida con el resto de la estancia. Lo
/// que no se hace nunca es dar un cobro por hecho sin que alguien diga cómo
/// entró el dinero.
/// </para>
/// </remarks>
public sealed record CareCollection(PaymentProvider Method, string? Reference);

/// <summary>
/// Lo que quedó escrito al entregar un pedido.
/// </summary>
/// <param name="Charged">Lo que se sumó al folio. Cero en las cortesías.</param>
/// <param name="ChargeReference">El folio del cargo, o <c>null</c> si no hubo.</param>
/// <param name="PaymentId">El cobro de <c>core.Payments</c>, si se pagó al entregar.</param>
/// <remarks>
/// La pantalla puede decir «cargado al folio» o «cobrado al entregar» porque
/// esto lo devuelve la misma operación que lo escribió, no porque lo suponga.
/// </remarks>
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
    // «Anulada» y no «Cancelada»: el servicio se dio y el dinero se devolvió.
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
