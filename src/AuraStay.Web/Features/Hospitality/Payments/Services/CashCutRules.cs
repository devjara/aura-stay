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
/// <remarks>
/// <para>
/// <see cref="Validate"/> y <see cref="Reconcile"/> nacieron en
/// <c>CashShiftMockService</c>; se mudaron aquí sin cambiar su comportamiento
/// para que el servidor y la vista previa juzguen un corte con la misma vara.
/// </para>
/// <para>
/// Lo que el servidor añade y la vista no puede: el esperado lo recalcula él
/// con lo que hay en la base, y las identidades se buscan en el personal real
/// de la propiedad, no en una lista que mande el navegador.
/// </para>
/// </remarks>
public static class CashCutRules
{
    public const string FinalPrefix = "Z-";
    public const string PartialPrefix = "X-";
    public const int MaxConcept = 200;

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
        if ((draft.CountedCash != shift.ExpectedCash || Reconcile(shift, draft).Any(x => x.Difference != 0)) && string.IsNullOrWhiteSpace(draft.Notes))
            return "Escribe el motivo de las diferencias de efectivo, transferencias o terminal POS.";
        if (draft.Notes.Length > 1000) return "Las observaciones admiten hasta 1000 caracteres.";
        return null;
    }

    /// <summary>
    /// Cómo se sabe quién contó.
    /// </summary>
    /// <remarks>
    /// Solo la sesión está comprobada. Si contó otra persona, el ticket lo
    /// dice: un arqueo que afirma una identidad que nadie verificó es peor que
    /// uno que admite que es declarada.
    /// </remarks>
    public static string IdentitySource(string countedById, string recordedById) =>
        countedById == recordedById ? SessionIdentity : DeclaredIdentity;

    /// <summary>El fondo de apertura: cero o más, con centavos exactos.</summary>
    public static decimal OpeningFloat(decimal value) =>
        value < 0 || value > 1_000_000 || decimal.Round(value, 2) != value
            ? throw new InvalidOperationException("El fondo de apertura debe ser cero o más, con hasta dos decimales.")
            : value;

    /// <summary>
    /// Una salida de efectivo: con concepto, positiva y sin sacar más de lo que hay.
    /// </summary>
    /// <param name="cashOnHand">El efectivo esperado en caja en este momento.</param>
    public static (string Concept, decimal Amount) Outflow(string concept, decimal amount, decimal cashOnHand)
    {
        var clean = InputSanitizer.Text(concept ?? "", MaxConcept) ?? "";

        if (string.IsNullOrWhiteSpace(clean))
            throw new InvalidOperationException("Indica el concepto de la salida de efectivo.");

        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            throw new InvalidOperationException("El importe debe ser mayor que cero, con hasta dos decimales.");

        if (amount > cashOnHand)
            throw new InvalidOperationException(
                $"No puede salir más efectivo del que hay en caja ({CashDisplay.Money(cashOnHand)}).");

        return (clean, amount);
    }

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
/// <remarks>
/// Lo llaman los cuatro sitios que escriben en <c>core.Payments</c> desde
/// recepción: el alta de reserva con anticipo, Pagos (cobro y reembolso) y la
/// entrega de un pedido cobrado. Las pasarelas no se sellan: llegan solas y el
/// corte las cuenta por la ventana del turno.
/// </remarks>
public static class CashShiftStamp
{
    /// <summary>El turno abierto de la propiedad, si lo hay y el método es de mostrador.</summary>
    public static async Task<Guid?> ForAsync(AppDbContext db, Guid propertyId, PaymentProvider provider,
        CancellationToken ct = default)
    {
        if (!CashCutRules.DeskProviders.Contains(provider)) return null;

        return await db.CashShifts.IgnoreQueryFilters()
            .Where(s => s.PropertyId == propertyId && s.Status == CashShiftStatus.Open)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);
    }
}
