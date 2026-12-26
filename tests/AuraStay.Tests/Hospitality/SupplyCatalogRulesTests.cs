using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Xunit;

namespace AuraStay.Tests.Hospitality;

/// <summary>Las cuentas, los filtros y las validaciones del almacén, sin base: con los insumos que se siembran.</summary>
public sealed class SupplyCatalogRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 1);
    private readonly SupplySeed _seed = new(new DateTimeOffset(Today.ToDateTime(new TimeOnly(14, 0)), TimeZoneInfo.Local.GetUtcOffset(Today.ToDateTime(new TimeOnly(14, 0)))), "Suite Aura");

    [Fact]
    public void Every_stock_is_the_sum_of_its_movements()
    {
        var kpis = _seed.Kpis(Today);

        Assert.Equal(12, kpis.ActiveItems);
        Assert.Equal(5, kpis.LowItems);
        Assert.Equal(1, kpis.ExhaustedItems);
        Assert.Equal(3, kpis.EntriesToday);
        Assert.Equal(5, kpis.ExitsToday);
        Assert.Equal(8, kpis.MovementsToday);
        Assert.All(_seed.Items, item => Assert.Equal(item.Stock, _seed.Movements.Where(x => x.ItemId == item.Id).Sum(x => x.Delta)));
    }

    [Fact]
    public void Low_stock_includes_zero_once_and_uses_an_inclusive_minimum()
    {
        var equal = _seed.Items.Single(x => x.Sku == "INS-008");
        Assert.Equal(equal.Stock, equal.Minimum);
        Assert.True(equal.Low);
        Assert.False(equal.Exhausted);

        var alerts = _seed.Items.Where(new SupplyCatalogFilter { State = "alert" }.Matches).ToArray();
        Assert.Equal(_seed.Kpis(Today).LowItems, alerts.Length);
        Assert.Single(alerts, x => x.Exhausted);
    }

    [Fact]
    public void Catalog_filters_combine_supplier_location_stock_and_activation()
    {
        var filter = new SupplyCatalogFilter { Search = "Valle", Category = new(SupplyTags.Cleaning.Id), State = "alert", Location = "General" };
        Assert.Single(_seed.Items, filter.Matches);

        var inactive = _seed.Items[0] with { Active = false };
        Assert.False(new SupplyCatalogFilter().Matches(inactive));
        Assert.True(new SupplyCatalogFilter { IncludeInactive = true }.Matches(inactive));
    }

    [Fact]
    public void History_filters_keep_today_separate_from_opening_stock_and_search_the_actor()
    {
        Assert.Equal(8, _seed.Movements.Count(x => new SupplyHistoryFilter().Matches(x, Today)));
        Assert.True(_seed.Movements.Count(x => new SupplyHistoryFilter { Period = "" }.Matches(x, Today)) > 8);

        var byActor = _seed.Movements.Where(x => new SupplyHistoryFilter { Search = "Gerencia" }.Matches(x, Today)).ToArray();
        Assert.NotEmpty(byActor);
        Assert.All(byActor, x => Assert.Equal("Gerencia", x.Staff));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000001)]
    public void Negative_or_excessive_stock_is_invalid(int stock) =>
        Assert.NotNull(SupplyRules.ValidateItem(new() { Name = "Insumo", Sku = "INS-999", Stock = stock }));

    [Fact]
    public void Progress_handles_zero_minimum_without_dividing_by_zero()
    {
        var item = new SupplyItemCard(Guid.NewGuid(), "Insumo", "INS-100", SupplyTags.Food, SupplyUnit.Piece, SupplyLocation.General, 0, 0, null, "");
        Assert.Equal(0, item.Progress);
        Assert.Equal(100, (item with { Stock = 1 }).Progress);
        Assert.Equal(50, (item with { Stock = 5, Minimum = 5 }).Progress);
    }

    [Fact]
    public void Missing_cost_invalid_payment_and_paid_courtesy_are_rejected()
    {
        var item = _seed.Items[0];
        var entry = new SupplyMovementDraft
        {
            ItemId = item.Id, ExpectedVersion = item.Version, Kind = SupplyMovementKind.Entry, Quantity = 2,
            PurchaseUnitCost = null, Payment = SupplyPayment.Cash, Reference = "Proveedor · Ticket 410"
        };
        Assert.NotNull(SupplyRules.ValidateMovement(entry, item));
        entry.PurchaseUnitCost = 10;
        entry.Payment = (SupplyPayment)99;
        Assert.NotNull(SupplyRules.ValidateMovement(entry, item));
        entry.Payment = SupplyPayment.Courtesy;
        Assert.NotNull(SupplyRules.ValidateMovement(entry, item));
        entry.PurchaseUnitCost = 0;
        Assert.Null(SupplyRules.ValidateMovement(entry, item));
    }

    /// <summary>A las compras de hoy se suman dos anteriores para que cada periodo tenga algo que dejar fuera.</summary>
    [Fact]
    public void Purchase_filters_combine_period_payment_search_and_variation()
    {
        var first = _seed.Purchases[0];
        SupplyPurchaseRow[] rows = [.. _seed.Purchases, first with { At = first.At.AddDays(-10) }, first with { At = first.At.AddDays(-35) }];

        Assert.Equal(3, rows.Count(x => new SupplyPurchaseFilter().Matches(x, Today)));
        Assert.Equal(4, rows.Count(x => new SupplyPurchaseFilter { Period = "days" }.Matches(x, Today)));
        Assert.Equal(5, rows.Count(x => new SupplyPurchaseFilter { Period = "" }.Matches(x, Today)));
        Assert.Single(rows, x => new SupplyPurchaseFilter { Search = "ins-007", Payment = "Transfer", Variation = "down" }.Matches(x, Today));

        var week = new SupplyPurchaseFilter { Period = "week" };
        Assert.False(week.Matches(first with { At = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero) }, Today));
        Assert.False(week.Matches(first with { At = new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero) }, Today));
    }

    [Fact]
    public void Financial_kpis_reconcile_cash_bank_and_category_totals()
    {
        var kpis = _seed.Kpis(Today);
        var month = _seed.Purchases.Where(x => new SupplyPurchaseFilter().Matches(x, Today)).ToArray();

        Assert.NotEmpty(month);
        Assert.Equal(month.Sum(x => x.Total), kpis.MonthlySpend);
        Assert.Equal(kpis.MonthlyCash + kpis.MonthlyBank, kpis.MonthlySpend);
        Assert.Equal(month.GroupBy(x => x.Category).Sum(x => x.Sum(y => y.Total)), kpis.MonthlySpend);
    }

    [Fact]
    public void Variations_handle_zero_unknown_and_equal_costs_and_round_totals_to_cents()
    {
        var purchase = _seed.Purchases[0];
        Assert.Equal("Sin cambio", (purchase with { PreviousCost = 10, UnitCost = 10 }).VariationLabel);
        Assert.Equal("Sin referencia", (purchase with { PreviousCost = null }).VariationLabel);
        Assert.Null((purchase with { PreviousCost = 0 }).Variation);
        Assert.Equal("Nuevo costo", (purchase with { PreviousCost = 0, UnitCost = 10 }).VariationLabel);
        Assert.Equal("↑ +13.6%", (purchase with { PreviousCost = 220, UnitCost = 250 }).VariationLabel);
        Assert.Equal("↓ -5.0%", (purchase with { PreviousCost = 100, UnitCost = 95 }).VariationLabel);
        Assert.Equal(1.01m, (purchase with { Quantity = .5m, UnitCost = 2.01m }).Total);
    }

    [Fact]
    public void A_capture_left_out_of_the_filter_is_still_counted()
    {
        var draft = new SupplyCountDraft { CounterId = "ana", Lines = [.. _seed.Items.Select(x => new SupplyCountLineDraft(x))] };
        draft.Lines.Single(x => x.Item.Sku == "INS-009").Counted = 11;
        draft.Location = SupplyLocation.Reception.ToString();

        Assert.Equal(1, draft.CapturedOutsideFilter);
    }
}
