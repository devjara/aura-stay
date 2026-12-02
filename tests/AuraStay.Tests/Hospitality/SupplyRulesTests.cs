using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Xunit;

namespace AuraStay.Tests.Hospitality;

/// <summary>
/// Las reglas del almacén que comparten el mock y el servicio sobre SQL, y el
/// puente entre los enums de la pantalla y los de la base.
/// </summary>
public class SupplyRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);

    private static SupplyItemCard Item(decimal stock = 10, long version = 3, SupplyUnit unit = SupplyUnit.Piece) =>
        new(Guid.NewGuid(), "Café", "INS-001", SupplyCategory.Food, unit, SupplyLocation.Kitchen, stock, 5, 100, "Tostador", true, version);

    /// <summary>
    /// La conversión entre vista y dominio es numérica: solo es correcta si
    /// cada par tiene los mismos miembros en el mismo orden. Añadir uno a un
    /// lado sin el otro tiene que romper aquí y no en la base.
    /// </summary>
    [Theory]
    [InlineData(typeof(SupplyCategory), typeof(StockCategory))]
    [InlineData(typeof(SupplyUnit), typeof(StockMeasure))]
    [InlineData(typeof(SupplyLocation), typeof(StockPlace))]
    [InlineData(typeof(SupplyMovementKind), typeof(StockMovementType))]
    [InlineData(typeof(SupplyArea), typeof(StockArea))]
    [InlineData(typeof(SupplyPayment), typeof(StockPayment))]
    public void View_and_domain_enums_have_the_same_members_in_the_same_order(Type view, Type domain)
    {
        Assert.Equal(Enum.GetNames(view), Enum.GetNames(domain));
        Assert.Equal(Enum.GetValues(view).Cast<object>().Select(Convert.ToInt32), Enum.GetValues(domain).Cast<object>().Select(Convert.ToInt32));
    }

    /// <summary>Ida y vuelta sin pérdida para cada forma de pago.</summary>
    [Fact]
    public void Every_payment_survives_the_round_trip() =>
        Assert.All(Enum.GetValues<SupplyPayment>(), p => Assert.Equal(p, SupplyRules.ToView(SupplyRules.ToStock(p))));

    /// <summary>Un conteo trae el total físico: el saldo pasa a ser lo contado, no se suma.</summary>
    [Theory]
    [InlineData(SupplyMovementKind.Entry, 10, 4, 14)]
    [InlineData(SupplyMovementKind.Exit, 10, 4, 6)]
    [InlineData(SupplyMovementKind.Count, 10, 4, 4)]
    public void The_balance_after_a_movement_depends_on_its_kind(SupplyMovementKind kind, int stock, int quantity, int after) =>
        Assert.Equal(after, SupplyRules.After(kind, stock, quantity));

    /// <summary>
    /// Una entrada se guarda como compra y un conteo como conteo, diga lo que
    /// diga el área del formulario.
    /// </summary>
    [Theory]
    [InlineData(SupplyMovementKind.Entry, SupplyArea.Kitchen, SupplyArea.Purchase)]
    [InlineData(SupplyMovementKind.Count, SupplyArea.Units, SupplyArea.Count)]
    [InlineData(SupplyMovementKind.Exit, SupplyArea.Units, SupplyArea.Units)]
    public void The_stored_area_ignores_the_form_for_entries_and_counts(SupplyMovementKind kind, SupplyArea form, SupplyArea stored) =>
        Assert.Equal(stored, SupplyRules.Area(new SupplyMovementDraft { Kind = kind, Area = form }));

    /// <summary>
    /// La edición se valida contra la fila vigente: una versión vieja no
    /// pisa lo que otro guardó entretanto.
    /// </summary>
    [Fact]
    public void An_edit_with_a_stale_version_is_rejected()
    {
        var item = Item(version: 3);
        var draft = SupplyDraft.From(item) with { ExpectedVersion = 2 };

        Assert.Equal(SupplyRules.VersionConflict, SupplyRules.ValidateEdit(item, draft, hasMovements: false));
    }

    /// <summary>Con movimientos, la medida queda fija; sin ellos, todavía se puede corregir.</summary>
    [Fact]
    public void The_measure_is_fixed_only_after_the_first_movement()
    {
        var item = Item();
        var draft = SupplyDraft.From(item) with { Unit = SupplyUnit.Box };

        Assert.NotNull(SupplyRules.ValidateEdit(item, draft, hasMovements: true));
        Assert.Null(SupplyRules.ValidateEdit(item, draft, hasMovements: false));
    }

    /// <summary>Una cortesía con precio sería gasto escondido.</summary>
    [Fact]
    public void A_courtesy_must_cost_zero()
    {
        var item = Item();
        var draft = new SupplyMovementDraft
        {
            ItemId = item.Id, ExpectedVersion = item.Version, Kind = SupplyMovementKind.Entry, Quantity = 2,
            Reference = "Regalo del proveedor", Payment = SupplyPayment.Courtesy, PurchaseUnitCost = 5
        };

        Assert.NotNull(SupplyRules.ValidateMovement(draft, item));
        Assert.Null(SupplyRules.ValidateMovement(draft with { PurchaseUnitCost = 0 }, item));
    }

    /// <summary>
    /// Los indicadores no dependen de filtros: un insumo inactivo no suma
    /// valor, uno sin costo aporta cero, y una compra futura no cuenta en el mes.
    /// </summary>
    [Fact]
    public void The_kpis_count_only_active_stock_and_purchases_up_to_today()
    {
        var active = Item(stock: 2) with { UnitCost = 50 };
        var inactive = Item(stock: 100) with { Active = false };
        var unknown = Item(stock: 7) with { UnitCost = null };
        var at = new DateTimeOffset(Today.ToDateTime(new TimeOnly(10, 0)));

        SupplyPurchaseRow Purchase(DateTimeOffset when, SupplyPayment payment, decimal previous) =>
            new(Guid.NewGuid(), Guid.NewGuid(), active.Id, when, "Café", "INS-001", SupplyCategory.Food, SupplyUnit.Piece, 2, previous, 60, payment, "Nota");

        var kpis = SupplyRules.Kpis([active, inactive, unknown], [],
            [Purchase(at, SupplyPayment.Cash, 50), Purchase(at, SupplyPayment.Card, 60), Purchase(at.AddDays(3), SupplyPayment.Transfer, 50)], Today);

        Assert.Equal(100, kpis.WarehouseValue);
        Assert.Equal(240, kpis.MonthlySpend);
        Assert.Equal(120, kpis.MonthlyCash);
        Assert.Equal(120, kpis.MonthlyBank);
        Assert.Equal(1, kpis.MonthlyIncreases);
    }
}
