using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService.Services;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>En qué va una silla. Manda lo que más urge.</summary>
public enum SeatState
{
    Empty,
    Served,
    Kitchen,
    Ready,
    Pending,
    Clash
}

/// <summary>Un platillo de una silla, con lo justo para saber cómo va.</summary>
public sealed record SeatDish(int Seat, TableLineState State, bool IsReady, bool HasClash, int Quantity);

/// <summary>Cómo se dibuja una silla: su estado, cuántos platillos lo causan y sus alergias.</summary>
public sealed record SeatLook(int Seat, SeatState State, int Count, IReadOnlyList<DietFlag> Allergies)
{
    /// <summary>«2 por mandar», «Servida».</summary>
    public string Label => State switch
    {
        SeatState.Clash => "Alergia",
        SeatState.Pending => $"{Count} por mandar",
        SeatState.Ready => TableServiceText.Count(Count, "lista", "listas"),
        SeatState.Kitchen => $"{Count} en cocina",
        SeatState.Served => "Servida",
        _ => "Sin pedir"
    };

    /// <summary>La silla entera para quien no ve el dibujo.</summary>
    public string Description
    {
        get
        {
            var state = State == SeatState.Clash ? $"{TableServiceText.Count(Count, "platillo choca", "platillos chocan")} con su alergia" : Label.ToLowerInvariant();
            return $"Silla {Seat}, {state}{(Allergies.Count == 0 ? "" : $", alergias: {string.Join(", ", Allergies.Select(DietClash.Label))}")}";
        }
    }

    /// <summary>Todas las sillas de una mesa, de la primera a la última.</summary>
    public static IReadOnlyList<SeatLook> All(int people, IReadOnlyDictionary<int, IReadOnlyList<DietFlag>> flags, IEnumerable<SeatDish> dishes)
    {
        var bySeat = dishes.Where(d => d.State != TableLineState.Cancelled).ToLookup(d => d.Seat);
        return [.. Enumerable.Range(1, Math.Max(1, people)).Select(seat => Of(seat, [.. bySeat[seat]], DietClash.ForSeat(flags, seat)))];
    }

    private static SeatLook Of(int seat, IReadOnlyList<SeatDish> dishes, IReadOnlyList<DietFlag> allergies)
    {
        if (dishes.Count == 0) return new(seat, SeatState.Empty, 0, allergies);

        var state = dishes.Max(StateOf);
        return new(seat, state, dishes.Where(d => StateOf(d) == state).Sum(d => d.Quantity), allergies);
    }

    private static SeatState StateOf(SeatDish dish) => dish.State switch
    {
        TableLineState.Served => SeatState.Served,
        _ when dish.HasClash => SeatState.Clash,
        TableLineState.Pending => SeatState.Pending,
        _ => dish.IsReady ? SeatState.Ready : SeatState.Kitchen
    };
}
