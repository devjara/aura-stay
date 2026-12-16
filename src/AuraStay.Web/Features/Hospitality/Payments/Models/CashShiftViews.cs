using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Payments.Models;

public enum CashCutKind { Partial, Final }
public enum CashBankMethod { Transfer, Pos, Stripe, MercadoPago }
public sealed record CashStaffCard(string Id, string Name);
public sealed record CashAuditStamp(string StaffId, string Name, DateTimeOffset At);
public sealed record CashDenominationRow(decimal Value, bool IsBill, int Quantity)
{
    public decimal Subtotal => Value * Quantity;
}
public sealed class CashDenominationDraft(decimal value, bool isBill)
{
    public decimal Value { get; } = value;
    public bool IsBill { get; } = isBill;
    public int Quantity { get; set; }
    public decimal Subtotal => Value * Quantity;
}
public sealed record CashBankRow(CashBankMethod Method, decimal Expected, decimal Confirmed)
{
    public bool Automatic => Method is CashBankMethod.Stripe or CashBankMethod.MercadoPago;
    public decimal Difference => Confirmed - Expected;
    public string Label => Method switch
    {
        CashBankMethod.Transfer => "Transferencia bancaria", CashBankMethod.Pos => "Terminal POS (Tarjeta)",
        CashBankMethod.Stripe => "Stripe", _ => "Mercado Pago"
    };
}
public sealed record CashOutflowRow(Guid Id, DateTimeOffset At, string Concept, decimal Amount, CashAuditStamp RegisteredBy, bool IsSupplyPurchase);
/// <summary>
/// Una caja con sus importes. Si <see cref="IsBlind"/> es verdadero, es la caja abierta tal como la ve su dueño: sin cobros, reembolsos ni esperados de banco, y su <see cref="ExpectedCash"/> no vale.
/// </summary>
public sealed record CashShiftRow(Guid Id, string Code, CashAuditStamp OpenedBy, decimal OpeningFloat,
    decimal CashReceipts, decimal CashRefunds, IReadOnlyList<CashOutflowRow> Outflows, IReadOnlyList<CashBankRow> Banks)
{
    public bool IsBlind { get; init; }

    /// <summary>De dónde salió el fondo al abrir. <c>null</c> en las cajas de antes de guardarlo: no se adivina.</summary>
    public CashFloatSource? FloatSource { get; init; }

    public string? FloatSourceLabel => FloatSource switch
    {
        CashFloatSource.Personal => "Su fondo propio",
        CashFloatSource.Hotel => "El fondo del hotel",
        CashFloatSource.Manual => "Escrito al abrir",
        _ => null
    };

    public decimal ExpectedCash => OpeningFloat + CashReceipts - CashRefunds - Outflows.Sum(x => x.Amount);

    /// <summary>La misma caja, a ciegas: lo que delataría el esperado se va en cero.</summary>
    public CashShiftRow Blind() => this with
    {
        CashReceipts = 0m,
        CashRefunds = 0m,
        Banks = [.. Banks.Select(b => b with { Expected = 0m, Confirmed = 0m })],
        IsBlind = true
    };
}
public sealed class CashCutDraft
{
    public Guid CommandId { get; init; } = Guid.NewGuid();
    public Guid ShiftId { get; init; }
    public CashCutKind Kind { get; init; }
    public List<CashDenominationDraft> Denominations { get; } =
    [
        new(1000, true), new(500, true), new(200, true), new(100, true), new(50, true), new(20, true),
        new(10, false), new(5, false), new(2, false), new(1, false), new(.50m, false)
    ];
    public decimal TransferConfirmed { get; set; }
    public decimal PosConfirmed { get; set; }
    public string CountedById { get; set; } = "";
    public string ReceiverId { get; set; } = "";
    public string CounterPin { get; set; } = "";
    public decimal RetainedFloat { get; set; } = 1000;
    public string Notes { get; set; } = "";
    public decimal BillTotal => Denominations.Where(x => x.IsBill).Sum(x => x.Subtotal);
    public decimal CoinTotal => Denominations.Where(x => !x.IsBill).Sum(x => x.Subtotal);
    public decimal CountedCash => BillTotal + CoinTotal;
    public decimal Withdrawal => CountedCash - RetainedFloat;
}
public sealed record CashCutRow(Guid Id, Guid CommandId, string Code, CashCutKind Kind, CashShiftRow Shift,
    IReadOnlyList<CashDenominationRow> Denominations, IReadOnlyList<CashBankRow> Banks,
    CashAuditStamp CountedBy, CashAuditStamp? ReceivedBy, CashAuditStamp RecordedBy,
    decimal RetainedFloat, string Notes, string IdentitySource)
{
    public decimal BillTotal => Denominations.Where(x => x.IsBill).Sum(x => x.Subtotal);
    public decimal CoinTotal => Denominations.Where(x => !x.IsBill).Sum(x => x.Subtotal);
    public decimal CountedCash => BillTotal + CoinTotal;
    public decimal Difference => CountedCash - Shift.ExpectedCash;
    public bool HasBankDifference => Banks.Any(x => x.Difference != 0);
    public decimal Withdrawal => CountedCash - RetainedFloat;
    public string KindLabel => Kind == CashCutKind.Final ? "Cierre Z" : "Parcial X";

    /// <summary>Bandera roja: un Z cuya diferencia pasó del tope. Se queda aunque gerencia lo revise.</summary>
    public bool IsFlagged { get; init; }

    /// <summary>El tope del hotel al cortar, congelado. <c>null</c> en los cortes de antes de las cajitas.</summary>
    public decimal? DiscrepancyLimit { get; init; }

    /// <summary>La revisión de gerencia, si ya la hubo.</summary>
    public CashAuditStamp? ReviewedBy { get; init; }

    public string? ReviewNote { get; init; }

    public bool IsReviewed => ReviewedBy is not null;

    /// <summary>
    /// Si quien contó todavía puede explicar la diferencia: la hay, no la ha explicado y gerencia no la ha revisado. Es la misma regla con que el servidor acepta la explicación.
    /// </summary>
    public bool CanExplain => !IsReviewed && Notes.Length == 0 && (Difference != 0 || HasBankDifference);
}
public sealed record CashShiftSnapshot(CashShiftRow? Active, IReadOnlyList<CashCutRow> History, IReadOnlyList<CashStaffCard> Staff);
/// <summary>
/// La cajita de una persona en la vista de gerencia. Mientras está abierta no lleva lo esperado: nadie avisa antes de que cuente.
/// </summary>
public sealed record CashBoxDayRow(Guid ShiftId, string Code, CashStaffCard Holder, DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt, decimal OpeningFloat, decimal? Expected, decimal? Counted, Guid? FinalCutId,
    string? CutCode, string Notes, bool IsFlagged, int FlagsThisMonth, string? ReviewedByName, string? ReviewNote)
{
    public bool IsOpen => ClosedAt is null;
    public decimal? Difference => Expected is { } e && Counted is { } c ? c - e : null;
}

/// <summary>Las cajitas de un día y lo que suman los sobres entregados.</summary>
public sealed record CashBoxDay(DateOnly Day, decimal DiscrepancyLimit, IReadOnlyList<CashBoxDayRow> Boxes)
{
    public decimal Delivered => Boxes.Sum(b => b.Counted ?? 0m);
    public decimal Difference => Boxes.Sum(b => b.Difference ?? 0m);
    public int Flags => Boxes.Count(b => b.IsFlagged && b.ReviewedByName is null);
}

/// <summary>Las reglas de caja del hotel, como las edita gerencia.</summary>
public sealed record CashRules(decimal DiscrepancyLimit, decimal OutflowLimit, decimal DefaultFloat);

public static class CashDisplay
{
    public const string PreviewNotice = "Vista previa de cortes con datos de muestra. Los arqueos se conservan solo durante esta sesión y no modifican cobros, bancos ni compras reales.";
    public static string Money(decimal value) => value.ToString("C2", CultureInfo.GetCultureInfo("es-MX"));
    public static string Difference(decimal value) => value == 0 ? "Cuadrado $0.00" : value < 0 ? $"Faltante −{Money(-value)}" : $"Sobrante +{Money(value)}";
    public static string Tone(decimal value) => value == 0 ? "success" : value < 0 ? "danger" : "warning";
}
