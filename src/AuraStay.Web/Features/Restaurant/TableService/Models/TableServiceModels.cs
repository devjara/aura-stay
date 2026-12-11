using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Un platillo de la comanda, con las alergias de su silla con las que choca.</summary>
public sealed record TableLineView(
    Guid Id,
    int Seat,
    Guid? DishId,
    string Name,
    decimal UnitPrice,
    int Quantity,
    TableLineState State,
    string? Notes,
    Guid? CheckId,
    IReadOnlyList<DietFlag> Clashes,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc,
    DateTime? ServedAtUtc)
{
    public decimal LineTotal => UnitPrice * Quantity;

    public bool HasClash => Clashes.Count > 0;
}

/// <summary>Una cuenta de la mesa y las sillas que paga.</summary>
public sealed record TableCheckView(
    Guid Id,
    string Code,
    string Label,
    IReadOnlyList<int> Seats,
    decimal Subtotal,
    decimal TipCard,
    decimal TipCash,
    TableCheckBilling Billing,
    string? ChargeReference,
    DateTime? ClosedAtUtc)
{
    public bool IsClosed => ClosedAtUtc is not null;
}

/// <summary>La mesa como la ven Servicio y Cuentas.</summary>
public sealed record TableView(
    Guid ReservationId,
    Guid RestaurantId,
    string Restaurant,
    TimeOnly Time,
    string? Unit,
    string GuestName,
    int PartySize,
    TableStatus Status,
    Guid? BookingId,
    IReadOnlyDictionary<int, IReadOnlyList<DietFlag>> Flags,
    IReadOnlyList<TableLineView> Lines,
    IReadOnlyList<TableCheckView> Checks)
{
    /// <summary>Lo pedido, sin lo cancelado.</summary>
    public decimal Total => Lines.Where(l => l.State != TableLineState.Cancelled).Sum(l => l.LineTotal);

    public decimal Paid => Checks.Where(c => c.IsClosed).Sum(c => c.Subtotal);

    public decimal Due => Total - Paid;

    /// <summary>Sin nada pendiente: todas las líneas vivas están en una cuenta cerrada.</summary>
    public bool IsSettled => Lines.Any(l => l.State != TableLineState.Cancelled) && Due == 0;
}

/// <summary>Cómo se reparte la cuenta de una mesa.</summary>
public enum SplitMode
{
    /// <summary>Uno paga todo.</summary>
    One,

    /// <summary>Cada quien lo suyo.</summary>
    Each,

    /// <summary>Las sillas se reparten en grupos.</summary>
    Groups,

    /// <summary>Unas sillas pagan ahora y las demás quedan pendientes.</summary>
    Partial
}

/// <summary>
/// Lo que eligió el mesero: el modo y, según el modo, el grupo de cada silla o
/// quién paga ahora.
/// </summary>
public sealed record SplitRequest(
    SplitMode Mode,
    IReadOnlyDictionary<int, string>? Groups = null,
    IReadOnlyCollection<int>? PayNow = null);

/// <summary>Cómo se paga una cuenta y cuánto deja de propina.</summary>
public sealed record CheckPayment(TableCheckBilling Billing, decimal Tip = 0m, bool TipByCard = false, string? Reference = null);

/// <summary>La propina que dejó una cuenta cerrada.</summary>
public sealed record TipLine(Guid CheckId, string Code, string Table, DateTime ClosedAtUtc, Guid? ServedBy, string ServedByName, decimal Card, decimal Cash);

/// <summary>Lo que le toca a una persona en un reparto.</summary>
public sealed record TipShare(Guid UserId, string Name, decimal Amount);

/// <summary>Un reparto ya registrado.</summary>
public sealed record TipPayoutView(Guid Id, DateTime CreatedAtUtc, TipPayoutMethod Method, decimal Total, Guid CashOutflowId, IReadOnlyList<TipShare> Shares);

/// <summary>Las propinas de un día: lo que dejó cada cuenta y lo repartido.</summary>
public sealed record TipDay(DateOnly Day, IReadOnlyList<TipLine> Lines, IReadOnlyList<TipPayoutView> Payouts)
{
    public decimal Card => Lines.Sum(l => l.Card);

    public decimal Cash => Lines.Sum(l => l.Cash);

    public decimal Pool => Card + Cash;

    public decimal PaidOut => Payouts.Sum(p => p.Total);

    public decimal Remaining => Pool - PaidOut;
}

/// <summary>Un restaurante de la propiedad, para elegir dónde se sirve.</summary>
public sealed record VenueOption(Guid Id, string Name);

/// <summary>Una mesa del día en la lista de Servicio.</summary>
public sealed record TableSummary(
    Guid Id,
    string GuestName,
    int PartySize,
    TimeOnly Time,
    TableStatus Status,
    bool InHouse,
    int Pending,
    int InKitchen,
    bool Settled);

/// <summary>Un platillo de la carta, como lo ofrece Servicio.</summary>
public sealed record DishOption(Guid Id, string Name, decimal Price, bool Available, IReadOnlyList<Menus.Models.DietTag> Tags);

/// <summary>Alguien del equipo que puede recibir propina, con las cuentas que cerró ese día.</summary>
public sealed record StaffOption(Guid Id, string Name, string Role, int Checks, decimal Tips);
