using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Las reglas del almacén, compartidas por <see cref="SupplyMockService"/> y
/// <see cref="SupplyService"/>.
/// </summary>
/// <remarks>
/// Viven aquí para que las pruebas del mock cubran también el servicio real:
/// si una regla cambia en un sitio, cambia en los dos.
/// </remarks>
public static partial class SupplyRules
{
    /// <summary>Tope de existencia, mínimo y costo unitario.</summary>
    public const decimal MaxAmount = 1000000;

    public const string VersionConflict =
        "La existencia cambió desde que abriste el formulario. Ciérralo y vuelve a intentarlo con el saldo actualizado.";

    // ──────────────────────────────── validación ─────────────────────────────

    public static string? ValidateItem(SupplyDraft draft)
    {
        if (string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Name)) || draft.Name.Length > 120) return "Escribe un nombre de hasta 120 caracteres.";
        if (!SkuPattern().IsMatch(NormalizeSku(draft.Sku))) return "El SKU admite de 2 a 30 letras, números, guiones o guiones bajos.";
        if (!Enum.IsDefined(draft.Category) || !Enum.IsDefined(draft.Unit) || !Enum.IsDefined(draft.Location)) return "Selecciona categoría, unidad y ubicación válidas.";
        if (!ValidAmount(draft.Stock) || !ValidAmount(draft.Minimum)) return "Existencia y mínimo deben estar entre 0 y 1,000,000, con hasta tres decimales.";
        if (!IsFractional(draft.Unit) && (decimal.Truncate(draft.Stock) != draft.Stock || decimal.Truncate(draft.Minimum) != draft.Minimum)) return "Esta unidad de medida requiere cantidades enteras.";
        if (draft.UnitCost is { } cost && !ValidCost(cost)) return "El costo admite un importe no negativo con hasta dos decimales.";
        if (draft.Supplier.Length > 120) return "El proveedor admite hasta 120 caracteres.";
        return null;
    }

    public static string? ValidateMovement(SupplyMovementDraft draft, SupplyItemCard? item)
    {
        if (item is null) return "Selecciona un insumo del catálogo.";
        if (!item.Active) return "El insumo está inactivo. Reactívalo antes de registrar un movimiento.";
        if (!Enum.IsDefined(draft.Kind) || !Enum.IsDefined(draft.Area)) return "Selecciona un tipo y área válidos.";
        if (draft.Quantity is not { } quantity || !ValidAmount(quantity) || (draft.Kind != SupplyMovementKind.Count && quantity == 0)) return draft.Kind == SupplyMovementKind.Count ? "Indica el total contado: cero o una cantidad positiva con hasta tres decimales." : "La cantidad debe ser mayor que cero y tener hasta tres decimales.";
        if (!item.Fractional && decimal.Truncate(quantity) != quantity) return "Esta unidad de medida requiere cantidades enteras.";
        if (draft.Kind == SupplyMovementKind.Exit && quantity > item.Stock) return "La salida excede la existencia disponible. No se permiten saldos negativos.";
        if (draft.Kind == SupplyMovementKind.Entry && item.Stock + quantity > MaxAmount) return "La existencia resultante excede el límite de 1,000,000.";
        if (draft.Kind == SupplyMovementKind.Count && quantity == item.Stock) return "El conteo coincide con la existencia actual; no hay ajuste que registrar.";
        if (draft.Kind == SupplyMovementKind.Entry && string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Reference))) return "Indica el proveedor o referencia de la entrada.";
        if (draft.Kind == SupplyMovementKind.Count && string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Reference))) return "Indica el motivo del ajuste de conteo.";
        if (draft.Kind == SupplyMovementKind.Exit && draft.Area is SupplyArea.Purchase or SupplyArea.Count) return "Selecciona el área de destino de la salida.";
        if (draft.Reference.Length > 160 || draft.Notes.Length > 500) return "La referencia admite 160 caracteres y las notas 500.";
        if (draft.Kind == SupplyMovementKind.Entry)
        {
            if (draft.PurchaseUnitCost is not { } cost || !ValidCost(cost))
                return "Indica un costo unitario entre 0 y 1,000,000 con hasta dos decimales.";
            if (!Enum.IsDefined(draft.Payment)) return "Selecciona una forma de pago válida.";
            if (draft.Payment == SupplyPayment.Courtesy && cost != 0) return "Una cortesía debe tener costo cero.";
        }
        return null;
    }

    /// <summary>Qué impide guardar un insumo existente, comparado con su fila vigente.</summary>
    public static string? ValidateEdit(SupplyItemCard existing, SupplyDraft draft, bool hasMovements)
    {
        if (existing.Version != draft.ExpectedVersion) return VersionConflict;
        if (existing.Unit != draft.Unit && hasMovements) return "La unidad de medida no se puede cambiar después de registrar movimientos. Crea otro insumo para una presentación distinta.";
        if (!draft.Active && draft.Stock != existing.Stock) return "Reactiva el insumo antes de modificar sus existencias.";
        return null;
    }

    public static string NormalizeSku(string sku) => sku.Trim().ToUpperInvariant();

    public static bool IsFractional(SupplyUnit unit) => unit is SupplyUnit.Kilogram or SupplyUnit.Liter;

    /// <summary>
    /// El nombre de quien registra, saneado.
    /// </summary>
    /// <remarks>
    /// El servicio real lo toma de la sesión; nunca de un campo del cliente.
    /// </remarks>
    public static string Actor(string? name) =>
        InputSanitizer.Text(name, 120) ?? throw new InvalidOperationException("No se pudo identificar al personal que registra el cambio.");

    /// <summary>
    /// El saldo después del movimiento.
    /// </summary>
    /// <remarks>
    /// Un conteo trae el total físico, no un incremento: el saldo pasa a ser
    /// exactamente lo contado.
    /// </remarks>
    public static decimal After(SupplyMovementKind kind, decimal stock, decimal quantity) => kind switch
    {
        SupplyMovementKind.Entry => stock + quantity,
        SupplyMovementKind.Exit => stock - quantity,
        _ => quantity
    };

    /// <summary>El área que se guarda: una entrada es siempre compra y un conteo, conteo.</summary>
    public static SupplyArea Area(SupplyMovementDraft draft) => draft.Kind switch
    {
        SupplyMovementKind.Entry => SupplyArea.Purchase,
        SupplyMovementKind.Count => SupplyArea.Count,
        _ => draft.Area
    };

    // ──────────────────────────────── indicadores ────────────────────────────

    /// <summary>
    /// Los cuatro indicadores de la cabecera.
    /// </summary>
    /// <remarks>
    /// No dependen de los filtros de las pestañas. Un insumo sin costo conocido
    /// aporta cero al valor del almacén. «Este mes» excluye fechas futuras.
    /// </remarks>
    public static SupplyKpis Kpis(IReadOnlyList<SupplyItemCard> items, IReadOnlyList<SupplyMovementRow> movements,
        IReadOnlyList<SupplyPurchaseRow> purchases, DateOnly today)
    {
        var todays = movements.Where(x => DateOnly.FromDateTime(x.At.LocalDateTime) == today).ToArray();
        var month = purchases.Where(x => new SupplyPurchaseFilter().Matches(x, today)).ToArray();

        return new(items.Count(x => x.Active), items.Count(x => x.Active && x.Low), items.Count(x => x.Active && x.Exhausted),
            todays.Count(x => x.Kind == SupplyMovementKind.Entry), todays.Count(x => x.Kind == SupplyMovementKind.Exit), todays.Count(x => x.Kind == SupplyMovementKind.Count))
        {
            WarehouseValue = items.Where(x => x.Active).Sum(x => x.Stock * (x.UnitCost ?? 0)),
            MonthlySpend = month.Sum(x => x.Total),
            MonthlyCash = month.Where(x => x.Payment == SupplyPayment.Cash).Sum(x => x.Total),
            MonthlyBank = month.Where(x => x.Payment is SupplyPayment.Transfer or SupplyPayment.Card).Sum(x => x.Total),
            MonthlyIncreases = month.Count(x => x.Increased)
        };
    }

    // ──────────────────────────────── dominio ↔ vista ────────────────────────
    //
    // Los pares tienen los mismos miembros en el mismo orden; una prueba lo
    // comprueba por nombre. Por eso basta con la conversión numérica.

    public static StockCategory ToStock(SupplyCategory value) => (StockCategory)(int)value;
    public static StockMeasure ToStock(SupplyUnit value) => (StockMeasure)(int)value;
    public static StockPlace ToStock(SupplyLocation value) => (StockPlace)(int)value;
    public static StockMovementType ToStock(SupplyMovementKind value) => (StockMovementType)(int)value;
    public static StockArea ToStock(SupplyArea value) => (StockArea)(int)value;
    public static StockPayment ToStock(SupplyPayment value) => (StockPayment)(int)value;

    public static SupplyCategory ToView(StockCategory value) => (SupplyCategory)(int)value;
    public static SupplyUnit ToView(StockMeasure value) => (SupplyUnit)(int)value;
    public static SupplyLocation ToView(StockPlace value) => (SupplyLocation)(int)value;
    public static SupplyMovementKind ToView(StockMovementType value) => (SupplyMovementKind)(int)value;
    public static SupplyArea ToView(StockArea value) => (SupplyArea)(int)value;
    public static SupplyPayment ToView(StockPayment value) => (SupplyPayment)(int)value;

    private static bool ValidAmount(decimal value) => value >= 0 && value <= MaxAmount && decimal.Round(value, 3) == value;
    private static bool ValidCost(decimal value) => value >= 0 && value <= MaxAmount && decimal.Round(value, 2) == value;

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{1,29}$")]
    private static partial Regex SkuPattern();
}
