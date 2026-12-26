using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Las reglas del arqueo, sin base de datos.
/// </summary>
public static class CashCutRules
{
    public const string FinalPrefix = "Z-";
    public const string PartialPrefix = "X-";
    public const int MaxConcept = 200;
    public const int MaxNotes = 1000;

    /// <summary>Lo que se puede cobrar desde el mostrador, y por tanto se sella con el turno.</summary>
    public static readonly PaymentProvider[] DeskProviders =
        [PaymentProvider.Cash, PaymentProvider.Transfer, PaymentProvider.PosTerminal];

    public const string SessionIdentity = "Sesión actual";
    public const string DeclaredIdentity = "Identidad declarada en mostrador; sin verificación";

    public static IReadOnlyList<CashBankRow> Reconcile(CashShiftRow shift, CashCutDraft draft) => shift.Banks.Select(x => x with
    {
        Confirmed = x.Method switch { CashBankMethod.Transfer => draft.TransferConfirmed, CashBankMethod.Pos => draft.PosConfirmed, _ => x.Expected }
    }).ToArray();

    public static string? Validate(CashShiftRow shift, CashCutDraft draft, IReadOnlyList<CashStaffCard> staff)
    {
        if (!Enum.IsDefined(draft.Kind)) return "El tipo de corte no es válido.";
        var canonical = new CashCutDraft().Denominations;
        if (draft.Denominations.Count != canonical.Count || canonical.Any(x => draft.Denominations.Count(y => y.Value == x.Value && y.IsBill == x.IsBill) != 1))
            return "El desglose debe incluir todas las denominaciones, sin duplicados.";
        if (draft.Denominations.Any(x => x.Quantity < 0 || x.Quantity > 1_000_000)) return "Cada cantidad debe ser un entero entre cero y un millón.";
        if (staff.All(x => x.Id != draft.CountedById)) return "Selecciona quién contó el efectivo.";
        if (draft.Kind == CashCutKind.Final && string.IsNullOrEmpty(draft.ReceiverId)) return "Selecciona quién recibe o audita el cierre Z.";
        if (!string.IsNullOrEmpty(draft.ReceiverId) && staff.All(x => x.Id != draft.ReceiverId)) return "El responsable que recibe no es válido.";
        if (draft.ReceiverId == draft.CountedById) return "Quien recibe o audita debe ser distinto de quien cuenta.";
        if (draft.CounterPin.Length > 0 && (draft.CounterPin.Length != 4 || draft.CounterPin.Any(c => c is < '0' or > '9')))
            return "El PIN de mostrador debe tener cuatro dígitos.";
        decimal[] amounts = [draft.TransferConfirmed, draft.PosConfirmed, draft.RetainedFloat];
        if (amounts.Any(x => x < 0 || x > 1_000_000_000 || decimal.Round(x, 2) != x)) return "Los importes deben ser positivos o cero y tener hasta dos decimales.";
        if (draft.RetainedFloat > draft.CountedCash) return "El fondo para el siguiente turno no puede superar el efectivo contado.";
        if (draft.Notes.Length > MaxNotes) return $"Las observaciones admiten hasta {MaxNotes} caracteres.";
        return null;
    }

    /// <summary>Si el corte guardado se aparta de lo esperado, en efectivo o en banco.</summary>
    /// <summary>
    /// De dónde salió el fondo: si coincide con el propio de la persona, es el suyo; si no tiene propio y coincide con el del hotel, es el del hotel; si no, se escribió a mano.
    /// </summary>
    public static CashFloatSource FloatSource(decimal amount, decimal? personal, decimal hotelDefault) => personal switch
    {
        { } own when own == amount => CashFloatSource.Personal,
        null when hotelDefault == amount => CashFloatSource.Hotel,
        _ => CashFloatSource.Manual
    };

    public static bool HasDifference(Common.Persistence.Entities.CashCut cut) =>
        cut.CountedCash != cut.ExpectedCash
        || cut.TransferConfirmed != cut.TransferExpected
        || cut.PosConfirmed != cut.PosExpected;

    /// <summary>
    /// Cómo se sabe quién contó.
    /// </summary>
    public static string IdentitySource(string countedById, string recordedById) =>
        countedById == recordedById ? SessionIdentity : DeclaredIdentity;

    /// <summary>
    /// Bandera roja: un Z cuyo efectivo contado se aparta de lo esperado más que el tope del hotel.
    /// </summary>
    public static bool IsFlagged(CashCutKind kind, decimal expected, decimal counted, decimal limit) =>
        kind == CashCutKind.Final && Math.Abs(counted - expected) > limit;

    /// <summary>El fondo de apertura: cero o más, con centavos exactos.</summary>
    public static decimal OpeningFloat(decimal value) =>
        value < 0 || value > 1_000_000 || decimal.Round(value, 2) != value
            ? throw new InvalidOperationException("El fondo de apertura debe ser cero o más, con hasta dos decimales.")
            : value;

    /// <summary>
    /// Una salida de efectivo: con concepto, positiva y sin sacar más de lo que hay.
    /// </summary>
    public static (string Concept, decimal Amount) Outflow(string concept, decimal amount, decimal cashOnHand)
    {
        var clean = InputSanitizer.Text(concept ?? "", MaxConcept) ?? "";

        if (string.IsNullOrWhiteSpace(clean))
            throw new InvalidOperationException("Indica el concepto de la salida de efectivo.");

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new InvalidOperationException("El importe debe ser mayor que cero, con hasta dos decimales.");

        if (amount > cashOnHand)
            throw new InvalidOperationException("No hay tanto efectivo en tu caja. Revisa el importe.");

        return (clean, amount);
    }

    public const string OutflowApprovalMessage =
        "Esta salida pasa del tope del hotel: la tiene que autorizar otra persona con el permiso crítico de Pagos y su PIN.";

    /// <summary>Si una salida pasa del tope del hotel y pide autorización con dos PIN.</summary>
    public static bool NeedsApproval(decimal amount, decimal outflowLimit) => amount > outflowLimit;

    /// <summary>El folio siguiente del turno del día: <c>T-20261203-01</c>.</summary>
    public static string NextShiftCode(DateOnly localDay, IEnumerable<string> existing)
    {
        var prefix = $"T-{localDay:yyyyMMdd}-";

        var last = existing
            .Where(c => c.StartsWith(prefix, StringComparison.Ordinal))
            .Select(c => int.TryParse(c[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}{last + 1:00}";
    }

    /// <summary>
    /// El folio siguiente de corte. X y Z comparten numeración, como en la
    /// vista previa: el número dice el orden, la letra la clase.
    /// </summary>
    public static string NextCutCode(CashCutKind kind, IEnumerable<string> existing)
    {
        var last = existing
            .Where(c => c.Length > 2 && (c.StartsWith(FinalPrefix, StringComparison.Ordinal) || c.StartsWith(PartialPrefix, StringComparison.Ordinal)))
            .Select(c => int.TryParse(c[2..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{(kind == CashCutKind.Final ? FinalPrefix : PartialPrefix)}{last + 1:0000}";
    }

    public static CashCutType ToEntity(CashCutKind kind) => kind == CashCutKind.Final ? CashCutType.Final : CashCutType.Partial;

    public static CashCutKind ToView(CashCutType type) => type == CashCutType.Final ? CashCutKind.Final : CashCutKind.Partial;
}

/// <summary>
/// El sello de turno de un cobro de mostrador.
/// </summary>
public static class CashShiftStamp
{
    public const string NoOpenBoxMessage = "Abre tu caja en Pagos antes de cobrar o devolver en efectivo.";

    /// <summary>
    /// La cajita abierta de quien mueve el dinero, si la tiene y el método es de mostrador. La deja marcada en el contexto: si se cierra antes de guardar, el movimiento no entra.
    /// </summary>
    public static async Task<Guid?> ForAsync(AppDbContext db, Guid propertyId, Guid? holderUserId, PaymentProvider provider,
        CancellationToken ct = default)
    {
        if (holderUserId is not { } holder || !CashCutRules.DeskProviders.Contains(provider)) return null;

        var shift = await db.CashShifts.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId && s.Status == CashShiftStatus.Open && s.OpenedByUserId == holder, ct);

        if (shift is null) return null;

        db.Entry(shift).Property(s => s.UpdatedAtUtc).CurrentValue = DateTime.UtcNow;
        db.Entry(shift).Property(s => s.UpdatedAtUtc).IsModified = true;
        return shift.Id;
    }

    /// <summary>
    /// Efectivo sin cajita abierta: ese dinero no entraría en ningún corte, así que no se registra.
    /// </summary>
    public static bool MissingCashBox(PaymentProvider provider, Guid? shiftId) =>
        provider == PaymentProvider.Cash && shiftId is null;

    /// <summary>Como <see cref="ForAsync"/>, pero el efectivo sin cajita abierta se rechaza.</summary>
    public static async Task<Guid?> RequireAsync(AppDbContext db, Guid propertyId, Guid? holderUserId, PaymentProvider provider,
        CancellationToken ct = default)
    {
        var shift = await ForAsync(db, propertyId, holderUserId, provider, ct);
        return MissingCashBox(provider, shift) ? throw new InvalidOperationException(NoOpenBoxMessage) : shift;
    }
}
