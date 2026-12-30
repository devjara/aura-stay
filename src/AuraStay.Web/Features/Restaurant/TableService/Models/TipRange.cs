namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Las propinas y los repartos entre dos días, ambos incluidos.</summary>
public sealed record TipRange(DateOnly From, DateOnly To, IReadOnlyList<TipLine> Lines, IReadOnlyList<TipPayoutView> Payouts)
{
    /// <summary>Los días que se pueden consultar, contando hoy.</summary>
    public const int MaxDays = 90;

    public decimal Card => Lines.Sum(l => l.Card);

    public decimal Cash => Lines.Sum(l => l.Cash);

    public decimal Pool => Card + Cash;

    public decimal PaidOut => Payouts.Sum(p => p.Total);

    public bool IsEmpty => Lines.Count == 0 && Payouts.Count == 0;

    /// <summary>El primer día que se puede consultar.</summary>
    public static DateOnly Earliest(DateOnly today) => today.AddDays(1 - MaxDays);

    /// <summary>Por qué no se puede consultar ese rango, o <c>null</c> si se puede.</summary>
    public static string? Problem(DateOnly from, DateOnly to, DateOnly today) =>
        from > to ? "El primer día no puede ser después del último." :
        to > today ? "Todavía no hay propinas de días que no han llegado." :
        from < Earliest(today) ? $"Solo se consultan los últimos {MaxDays} días." :
        null;
}
