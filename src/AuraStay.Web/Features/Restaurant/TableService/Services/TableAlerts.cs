using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Lo que se dicen cocina y sala: la comanda que entra y el platillo que ya está.</summary>
public static class TableAlerts
{
    /// <summary>Entró una comanda. Es para quien tiene el permiso de Cocina.</summary>
    public const string OrderSent = "restaurant.order_sent";

    /// <summary>Un platillo está listo. Es para quien lo pidió.</summary>
    public const string OrderReady = "restaurant.order_ready";

    public static readonly string[] Events = [OrderSent, OrderReady];

    private const int MaxLines = 12;
    private const int MaxMessage = 1900;

    /// <summary>A dónde lleva el aviso: a la mesa, no a Servicio a secas.</summary>
    public static string Destination(string eventKey, string fallback, Guid? reservationId) =>
        Events.Contains(eventKey) && reservationId is { } id ? $"{fallback}?mesa={id:D}" : fallback;

    /// <summary>La comanda para cocina. Las alergias van primero, y al webhook solo va que las hay.</summary>
    public static StaffAlert Sent(TableView view, IReadOnlyList<TableLineView> lines)
    {
        var allergies = lines.Select(l => l.Seat).Distinct().Order()
            .Select(seat => (Seat: seat, Flags: DietClash.ForSeat(view.Flags, seat)))
            .Where(s => s.Flags.Count > 0)
            .Select(s => $"silla {s.Seat}, {string.Join(" y ", s.Flags.Select(DietClash.Label))}")
            .ToList();

        var warning = allergies.Count == 0 ? "" : $"Alergias: {string.Join("; ", allergies)}. ";

        return new(OrderSent, $"Comanda nueva · {view.GuestName}", Clip($"{warning}{Dishes(lines)}. {view.Restaurant}."), null, view.ReservationId,
            Data(view, lines, allergies.Count > 0), Repeats: true);
    }

    /// <summary>Lo que ya puede llevarse a la mesa, un aviso por mesero. Quien lo marcó no se avisa a sí mismo.</summary>
    public static IReadOnlyList<StaffAlert> Ready(TableView view, IReadOnlyList<TableLineView> lines, Guid? markedBy) =>
    [
        .. lines.GroupBy(l => l.TakenBy)
            .Where(g => g.Key is null || g.Key != markedBy)
            .Select(g => new StaffAlert(OrderReady, $"Listo para servir · {view.GuestName}", Clip($"{Dishes([.. g])}. {view.Restaurant}."), null, view.ReservationId,
                Data(view, [.. g], g.Any(l => l.HasClash)), g.Key, Repeats: true))
    ];

    private static object Data(TableView view, IReadOnlyList<TableLineView> lines, bool allergies) => new
    {
        restaurant = view.Restaurant,
        guestName = view.GuestName,
        time = TableServiceText.Time(view.Time),
        hasAllergies = allergies,
        items = lines.Select(l => new { name = l.Name, quantity = l.Quantity, seat = l.Seat, notes = l.Notes })
    };

    private static string Dishes(IReadOnlyList<TableLineView> lines)
    {
        var shown = lines.Take(MaxLines).Select(l => $"{l.Quantity} × {l.Name} (silla {l.Seat}{(l.Notes is { } note ? $", {note}" : "")})");
        var rest = lines.Count - MaxLines;
        return string.Join(", ", shown) + (rest > 0 ? $" y {rest} más" : "");
    }

    private static string Clip(string text) => text.Length <= MaxMessage ? text : $"{text[..MaxMessage]}…";
}
