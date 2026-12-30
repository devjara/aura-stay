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
    DateTime? ServedAtUtc,
    DateTime? ReadyAtUtc = null,
    Guid? TakenBy = null)
{
    public decimal LineTotal => UnitPrice * Quantity;

    /// <summary>Cocina ya lo terminó y espera a que se lo lleven.</summary>
    public bool IsReady => State == TableLineState.InKitchen && ReadyAtUtc is not null;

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

    /// <summary>Lo de cocina que se puede servir de golpe: lo que ya está listo o, si cocina no ha marcado nada, todo. Lo que choca con una alergia va uno por uno.</summary>
    public IReadOnlyList<TableLineView> Servable
    {
        get
        {
            var kitchen = Lines.Where(l => l.State == TableLineState.InKitchen && !l.HasClash).ToList();
            return kitchen.Exists(l => l.IsReady) ? [.. kitchen.Where(l => l.IsReady)] : kitchen;
        }
    }

    /// <summary>Cuántas personas van en cada mesa física, como se guardó; <c>null</c> si nadie lo ha dicho.</summary>
    public string? TableSizes { get; init; }

    /// <summary>Los grupos que ya estaban sentados y se juntaron a esta mesa.</summary>
    public IReadOnlyList<SeatedGroup> Joined { get; init; } = [];

    /// <summary>Las mesas físicas, con las personas de cada una.</summary>
    public IReadOnlyList<int> Tables => TableLayout.Of(TableSizes, PartySize);

    /// <summary>Todos los grupos por orden de silla: el que recibió y los que se le juntaron.</summary>
    public IReadOnlyList<SeatedGroup> Groups =>
        [new(1, Math.Max(1, PartySize - Joined.Sum(g => g.People)), GuestName, BookingId, Unit), .. Joined.OrderBy(g => g.FirstSeat)];

    /// <summary>El grupo de una silla.</summary>
    public SeatedGroup GroupOf(int seat) => Groups.LastOrDefault(g => g.FirstSeat <= seat) ?? Groups[0];

    /// <summary>
    /// La estancia a la que se puede cargar lo de estas sillas; <c>null</c> si nadie se hospeda o si son de más de una.
    /// </summary>
    public SeatedGroup? FolioOf(IEnumerable<int> seats)
    {
        var stays = seats.Select(GroupOf).Where(g => g.BookingId is not null).DistinctBy(g => g.BookingId).ToList();
        return stays.Count == 1 ? stays[0] : null;
    }

    /// <summary>Cómo va cada silla, para dibujarla.</summary>
    public IReadOnlyList<SeatLook> Seats => SeatLook.All(PartySize, Flags,
        Lines.Select(l => new SeatDish(l.Seat, l.State, l.IsReady, l.HasClash, l.Quantity)));

    /// <summary>Los platillos que acaba de mover la operación que devolvió esta vista: los mandados o los marcados listos.</summary>
    public IReadOnlyList<TableLineView> Moved { get; init; } = [];

    /// <summary>Sin nada pendiente: todas las líneas vivas están en una cuenta cerrada.</summary>
    public bool IsSettled => Lines.Any(l => l.State != TableLineState.Cancelled)
        && Lines.All(l => l.State == TableLineState.Cancelled || Checks.Any(c => c.IsClosed && c.Id == l.CheckId));

    /// <summary>Ya pagó todo y la mesa quedó libre: no admite más platillos.</summary>
    public bool IsReleased => Status == TableStatus.Released || (Status == TableStatus.Seated && IsSettled);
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
    Partial,

    /// <summary>Cada grupo de unas mesas juntas paga lo de sus sillas.</summary>
    Tables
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

/// <summary>
/// Una mesa del día en la lista de Servicio, con lo que alimenta el pulso del
/// turno: lo servido, el choque de alergia sin servir y lo más antiguo en cocina.
/// </summary>
public sealed record TableSummary(
    Guid Id,
    string GuestName,
    int PartySize,
    TimeOnly Time,
    TableStatus Status,
    bool InHouse,
    int Pending,
    int InKitchen,
    bool Settled,
    int Served = 0,
    int Clashes = 0,
    DateTime? OldestSentUtc = null,
    string? Unit = null,
    int Ready = 0)
{
    /// <summary>Cuántas personas van en cada mesa física, como se guardó.</summary>
    public string? TableSizes { get; init; }

    /// <summary>Cómo va cada silla; vacío si no se ha pedido nada.</summary>
    public IReadOnlyList<SeatLook> Seats { get; init; } = [];

    /// <summary>Las mesas físicas, con las personas de cada una.</summary>
    public IReadOnlyList<int> Tables => TableLayout.Of(TableSizes, PartySize);

    /// <summary>Ya pagó todo y la mesa quedó libre.</summary>
    public bool IsReleased => Status == TableStatus.Released || (Status == TableStatus.Seated && Settled);

    /// <summary>Sigue ocupando la mesa.</summary>
    public bool IsSeated => Status == TableStatus.Seated && !Settled;

    /// <summary>Ya comió todo lo pedido: hay platillos y ninguno espera.</summary>
    public bool AllServed => !IsReleased && Served > 0 && Pending == 0 && InKitchen == 0 && Ready == 0;
}

/// <summary>Una cifra del pulso del turno, con su explicación corta.</summary>
public sealed record PulseFigure(string Key, int Value, string Label, string Hint);

/// <summary>
/// El pulso del turno: mesas sentadas, lo que falta mandar, lo que está en
/// cocina y las alertas de alergia. Sale de las mesas ya cargadas.
/// </summary>
public static class ShiftPulse
{
    public static IReadOnlyList<PulseFigure> From(IReadOnlyList<TableSummary> tables, DateTime utcNow)
    {
        var seated = tables.Where(t => t.IsSeated).ToList();
        var pending = tables.Where(t => t.Pending > 0).ToList();
        var kitchen = tables.Sum(t => t.InKitchen);
        var ready = tables.Sum(t => t.Ready);
        var oldest = LongestWait(tables);
        var clashes = tables.Where(t => t.Clashes > 0).ToList();

        return
        [
            new("pending", pending.Sum(t => t.Pending), "Por mandar a cocina", pending.Count switch
            {
                0 => "Nada esperando",
                1 => $"En {pending[0].GuestName}",
                _ => $"En {TableServiceText.Count(pending.Count, "mesa", "mesas")}"
            }),
            new("kitchen", kitchen, "En cocina", ready > 0 ? TableServiceText.Count(ready, "listo para servir", "listos para servir") : oldest is { OldestSentUtc: { } sent } ? $"{oldest.GuestName} espera hace {Minutes(utcNow - sent)}" : "Cocina libre"),
            new("clash", clashes.Sum(t => t.Clashes), "Alerta de alergia", clashes.Count switch
            {
                0 => "Sin choques por servir",
                1 => clashes[0].GuestName,
                _ => $"{clashes[0].GuestName} y {TableServiceText.Count(clashes.Count - 1, "mesa más", "mesas más")}"
            }),
            new("seated", seated.Count, "Mesas sentadas", $"{TableServiceText.Count(seated.Sum(t => t.PartySize), "comensal", "comensales")} en sala")
        ];
    }

    /// <summary>La mesa que más lleva esperando a la cocina, o ninguna.</summary>
    public static TableSummary? LongestWait(IReadOnlyList<TableSummary> tables) =>
        tables.Where(t => t.InKitchen > 0 && t.OldestSentUtc is not null).MinBy(t => t.OldestSentUtc);

    public static string Minutes(TimeSpan elapsed) =>
        TableServiceText.Count(Math.Max(0, (int)elapsed.TotalMinutes), "min", "min");
}

/// <summary>Un platillo de la carta, como lo ofrece Servicio.</summary>
public sealed record DishOption(Guid Id, string Name, decimal Price, bool Available, IReadOnlyList<Menus.Models.DietTag> Tags, IReadOnlyList<string> CustomTags);

/// <summary>Alguien del equipo que puede recibir propina, con las cuentas que cerró ese día.</summary>
public sealed record StaffOption(Guid Id, string Name, string Role, int Checks, decimal Tips);
