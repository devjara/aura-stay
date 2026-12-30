using AuraStay.Web.Common.Domain;
using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;

namespace AuraStay.Web.Features.Hospitality.Payments.Models;

/// <summary>Ventana de tiempo del corte.</summary>
public enum PaymentPeriod
{
    Today,
    Last7Days,
    ThisMonth,
    All
}

public static class PaymentPeriodText
{
    public static string Label(this PaymentPeriod period) => period switch
    {
        PaymentPeriod.Today => "Hoy",
        PaymentPeriod.Last7Days => "Últimos 7 días",
        PaymentPeriod.ThisMonth => "Este mes",
        PaymentPeriod.All => "Todo",
        _ => period.ToString()
    };

    /// <summary>
    /// Nombre del periodo para el fichero del corte.
    /// </summary>
    public static string Slug(this PaymentPeriod period) => period switch
    {
        PaymentPeriod.Today => "hoy",
        PaymentPeriod.Last7Days => "ultimos-7-dias",
        PaymentPeriod.ThisMonth => "este-mes",
        PaymentPeriod.All => "historico",
        _ => period.ToString().ToLowerInvariant()
    };

    /// <summary>
    /// El primer día que entra en el periodo. <c>null</c> = sin límite.
    /// </summary>
    public static DateOnly? From(this PaymentPeriod period, DateOnly today) => period switch
    {
        PaymentPeriod.Today => today,
        PaymentPeriod.Last7Days => today.AddDays(-6),
        PaymentPeriod.ThisMonth => new DateOnly(today.Year, today.Month, 1),
        _ => null
    };

    /// <summary>
    /// Último día incluido. Siempre hoy: el corte nunca mira al futuro.
    /// </summary>
    public static DateOnly? To(this PaymentPeriod period, DateOnly today) =>
        period == PaymentPeriod.All ? null : today;
}

/// <summary>
/// Los seis criterios de la barra de filtros.
/// </summary>
public sealed record PaymentFilter
{
    public string? Search { get; init; }

    /// <summary>
    /// Arranca en el mes en curso.
    /// </summary>
    public PaymentPeriod Period { get; init; } = PaymentPeriod.ThisMonth;

    /// <summary><c>null</c> = hospedaje, restaurante y eventos.</summary>
    public PaymentSource? Source { get; init; }

    /// <summary><c>null</c> = todos los métodos.</summary>
    public PaymentProvider? Provider { get; init; }

    /// <summary><c>null</c> = todos los conceptos.</summary>
    public PaymentType? Concept { get; init; }

    /// <summary><c>null</c> = todos los estados.</summary>
    public PaymentStatus? Status { get; init; }

    /// <summary>Hay algo que limpiar.</summary>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Period != PaymentPeriod.ThisMonth
        || Source is not null
        || Provider is not null
        || Concept is not null
        || Status is not null;

    public bool Matches(PaymentMovement movement, DateOnly today) =>
        MatchesExceptProvider(movement, today)
        && (Provider is null || movement.Provider == Provider);

    /// <summary>
    /// Todo menos el método.
    /// </summary>
    public bool MatchesExceptProvider(PaymentMovement movement, DateOnly today)
    {
        var day = DateOnly.FromDateTime(movement.PaidAtLocal);

        if (Period.From(today) is { } from && day < from)
            return false;

        if (Period.To(today) is { } to && day > to)
            return false;

        if (Source is not null && movement.Source != Source)
            return false;

        if (Concept is not null && movement.Concept != Concept)
            return false;

        if (Status is not null && movement.Status != Status)
            return false;

        if (!string.IsNullOrWhiteSpace(Search)
            && !movement.SearchBlob.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }
}

/// <summary>
/// Lo cobrado por un canal en el periodo, para el corte de caja.
/// </summary>
public readonly record struct MethodCut(PaymentProvider Provider, decimal Net, int Count)
{
    public string Label => Provider.Label();
    public string Icon => Provider.Icon();
    public string NetLabel => Money.Format(Net);

    public string CountLabel => Count == 1 ? "1 movimiento" : $"{Count:N0} movimientos";
}

/// <summary>
/// Los cuatro indicadores de la tira superior.
/// </summary>
public readonly record struct PaymentKpis(
    decimal GrossCollected,
    decimal Refunded,
    decimal GatewayNet,
    decimal DeskNet,
    int FailedCount,
    decimal PendingAmount,
    int PendingCount,
    decimal Outstanding)
{
    /// <summary>Lo que pasó por la caja y es del personal, no del negocio.</summary>
    public decimal Tips { get; init; }

    public static readonly PaymentKpis Empty = new(0m, 0m, 0m, 0m, 0, 0m, 0, 0m);

    /// <summary>
    /// Calcula la tira sobre los movimientos que el filtro deja ver.
    /// </summary>
    public static PaymentKpis From(IReadOnlyList<PaymentMovement> shown, decimal outstanding)
    {
        var settled = shown.Where(m => m.MovedMoney).ToList();

        var charges = settled.Where(m => !m.IsRefund && !m.IsTip).ToList();
        var refunds = settled.Where(m => m.IsRefund).ToList();

        decimal NetOf(Func<PaymentProvider, bool> side) =>
            charges.Where(m => side(m.Provider)).Sum(m => m.Amount)
            - refunds.Where(m => side(m.Provider)).Sum(m => m.Amount);

        var pending = shown.Where(m => m.Status == PaymentStatus.Pending).ToList();

        return new PaymentKpis(
            GrossCollected: charges.Sum(m => m.Amount),
            Refunded: refunds.Sum(m => m.Amount),
            GatewayNet: NetOf(p => p.IsGateway()),
            DeskNet: NetOf(p => !p.IsGateway()),
            FailedCount: shown.Count(m => m.Status == PaymentStatus.Failed),
            PendingAmount: pending.Sum(m => m.Amount),
            PendingCount: pending.Count,
            Outstanding: outstanding)
        {
            Tips = settled.Where(m => m.IsTip).Sum(m => m.Amount)
        };
    }

    /// <summary>Lo que de verdad entró: cobros menos devoluciones.</summary>
    public decimal NetCollected => GrossCollected - Refunded;

    /// <summary>Base de la mezcla. Puede ser cero, y puede ser negativa.</summary>
    private decimal MixBase => GatewayNet + DeskNet;

    /// <summary>
    /// Hay mezcla que repartir.
    /// </summary>
    public bool HasMix => MixBase > 0m && GatewayNet >= 0m && DeskNet >= 0m;

    public int GatewayPct => HasMix ? (int)Math.Round(GatewayNet / MixBase * 100m) : 0;

    /// <summary>El resto, para que los dos sumen cien exactos.</summary>
    public int DeskPct => HasMix ? 100 - GatewayPct : 0;

    public string MixLabel => HasMix
        ? $"{GatewayPct}% Pasarela · {DeskPct}% Recepción"
        : "—";

    public bool HasTrouble => Refunded > 0m || FailedCount > 0;
}
