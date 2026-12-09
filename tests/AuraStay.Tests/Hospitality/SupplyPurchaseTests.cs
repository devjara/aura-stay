using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Hospitality;

public sealed class SupplyPurchaseTests
{
    private static SupplyMockService Create() => new(clock: new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero)));
    private static SupplyMovementDraft Entry(SupplyItemCard item, decimal cost) => new()
    {
        ItemId = item.Id, ExpectedVersion = item.Version, Kind = SupplyMovementKind.Entry, Quantity = 2,
        PurchaseUnitCost = cost, Payment = SupplyPayment.Cash, Reference = "Proveedor · Ticket 410"
    };

    [Fact]
    public async Task Seed_purchases_link_new_entries_and_do_not_double_count_opening_stock()
    {
        var snapshot = await Create().GetSnapshotAsync();
        Assert.Equal(6, snapshot.Purchases.Count);
        Assert.True(snapshot.Purchases.Count(x => x.Increased) >= 2);
        Assert.Contains(snapshot.Purchases, x => x.Decreased);
        Assert.Equal(3, snapshot.Purchases.Select(x => x.Payment).Distinct().Count());
        Assert.All(snapshot.Purchases.Where(x => x.MovementId.HasValue), purchase =>
        {
            var movement = Assert.Single(snapshot.Movements, x => x.Id == purchase.MovementId);
            Assert.Equal(purchase.Quantity, movement.Delta);
            Assert.Equal(purchase.At, movement.At);
        });
        Assert.All(snapshot.Items, item => Assert.Equal(item.Stock, snapshot.Movements.Where(x => x.ItemId == item.Id).Sum(x => x.Delta)));
    }

    [Fact]
    public async Task An_entry_updates_stock_cost_purchase_and_monthly_totals_together()
    {
        var store = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0];
        var updated = await store.RegisterMovementAsync(Entry(item, 300), "Andrea");
        var after = await store.GetSnapshotAsync(); var purchase = after.Purchases.First();
        Assert.Equal(item.Stock + 2, updated.Stock); Assert.Equal(300m, updated.UnitCost);
        Assert.Equal(item.UnitCost, purchase.PreviousCost); Assert.Equal(600m, purchase.Total);
        Assert.Equal(before.Purchases.Count + 1, after.Purchases.Count);
        Assert.Equal(before.Kpis.MonthlySpend + 600, after.Kpis.MonthlySpend);
        Assert.Equal(before.Kpis.MonthlyCash + 600, after.Kpis.MonthlyCash);
        Assert.Equal(before.Kpis.MonthlyIncreases + 1, after.Kpis.MonthlyIncreases);
        Assert.Equal(after.Items.Where(x => x.Active).Sum(x => x.Stock * (x.UnitCost ?? 0)), after.Kpis.WarehouseValue);
    }

    [Fact]
    public async Task A_stale_entry_cannot_duplicate_a_purchase_or_change_the_latest_cost()
    {
        var store = Create(); var item = (await store.GetSnapshotAsync()).Items[0]; var entry = Entry(item, 300);
        await store.RegisterMovementAsync(entry, "Andrea"); var before = await store.GetSnapshotAsync();
        entry.PurchaseUnitCost = 400;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(entry, "Andrea"));
        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Purchases, after.Purchases); Assert.Equal(before.Items, after.Items);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000001)]
    [InlineData(1.001)]
    public async Task Invalid_purchase_costs_leave_every_ledger_unchanged(decimal cost)
    {
        var store = Create(); var before = await store.GetSnapshotAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Entry(before.Items[0], cost), "Andrea"));
        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Items, after.Items); Assert.Equal(before.Purchases, after.Purchases); Assert.Equal(before.Movements, after.Movements);
    }

    [Fact]
    public async Task Missing_cost_invalid_payment_and_paid_courtesy_are_rejected()
    {
        var store = Create(); var item = (await store.GetSnapshotAsync()).Items[0]; var entry = Entry(item, 10);
        entry.PurchaseUnitCost = null;
        Assert.NotNull(SupplyMockService.ValidateMovement(entry, item));
        entry.PurchaseUnitCost = 10; entry.Payment = (SupplyPayment)99;
        Assert.NotNull(SupplyMockService.ValidateMovement(entry, item));
        entry.Payment = SupplyPayment.Courtesy;
        Assert.NotNull(SupplyMockService.ValidateMovement(entry, item));
        entry.PurchaseUnitCost = 0;
        await store.RegisterMovementAsync(entry, "Andrea");
        Assert.Equal(0, (await store.GetSnapshotAsync()).Purchases.First().Total);
    }

    [Fact]
    public async Task Exits_counts_and_opening_balances_do_not_create_purchases()
    {
        var store = Create(); var snapshot = await store.GetSnapshotAsync(); var item = snapshot.Items[0];
        var exit = Entry(item, 999); exit.Kind = SupplyMovementKind.Exit; exit.Area = SupplyArea.Kitchen;
        var updated = await store.RegisterMovementAsync(exit, "Andrea");
        Assert.Equal(item.UnitCost, updated.UnitCost);
        var count = Entry(updated, 1); count.Kind = SupplyMovementKind.Count; count.Quantity = 0;
        await store.RegisterMovementAsync(count, "Andrea");
        await store.SaveAsync(new() { Name = "Nuevo", Sku = "INS-100", Stock = 2, UnitCost = 20 }, "Andrea");
        Assert.Equal(snapshot.Purchases, (await store.GetSnapshotAsync()).Purchases);
    }

    [Fact]
    public async Task Historical_costs_and_names_survive_later_catalog_edits()
    {
        var store = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0];
        var edit = SupplyDraft.From(item); edit.Name = "Otro nombre"; edit.UnitCost = 999;
        await store.SaveAsync(edit, "Andrea");
        Assert.Equal(before.Purchases, (await store.GetSnapshotAsync()).Purchases);
    }

    [Fact]
    public async Task Purchase_filters_combine_period_payment_search_and_variation()
    {
        var rows = (await Create().GetSnapshotAsync()).Purchases; var today = new DateOnly(2026, 12, 1);
        Assert.Equal(3, rows.Count(x => new SupplyPurchaseFilter().Matches(x, today)));
        Assert.Equal(5, rows.Count(x => new SupplyPurchaseFilter { Period = "days" }.Matches(x, today)));
        Assert.Equal(6, rows.Count(x => new SupplyPurchaseFilter { Period = "" }.Matches(x, today)));
        Assert.Single(rows, x => new SupplyPurchaseFilter { Search = "ins-007", Payment = "Transfer", Variation = "down" }.Matches(x, today));
        var filter = new SupplyPurchaseFilter { Period = "week" };
        Assert.False(filter.Matches(rows[0] with { At = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero) }, today));
        Assert.False(filter.Matches(rows[0] with { At = new DateTimeOffset(2026, 11, 24, 12, 0, 0, TimeSpan.Zero) }, today));
    }

    [Fact]
    public async Task Financial_kpis_reconcile_cash_bank_and_category_totals()
    {
        var snapshot = await Create().GetSnapshotAsync();
        var month = snapshot.Purchases.Where(x => new SupplyPurchaseFilter().Matches(x, new(2026, 12, 1))).ToArray();
        Assert.Equal(month.Sum(x => x.Total), snapshot.Kpis.MonthlySpend);
        Assert.Equal(snapshot.Kpis.MonthlyCash + snapshot.Kpis.MonthlyBank, snapshot.Kpis.MonthlySpend);
        Assert.Equal(month.GroupBy(x => x.Category).Sum(x => x.Sum(y => y.Total)), snapshot.Kpis.MonthlySpend);
    }

    [Fact]
    public async Task Variations_handle_zero_unknown_and_equal_costs_and_round_totals_to_cents()
    {
        var purchase = (await Create().GetSnapshotAsync()).Purchases[0];
        Assert.Equal("Sin cambio", (purchase with { PreviousCost = 10, UnitCost = 10 }).VariationLabel);
        Assert.Equal("Sin referencia", (purchase with { PreviousCost = null }).VariationLabel);
        Assert.Null((purchase with { PreviousCost = 0 }).Variation);
        Assert.Equal("Nuevo costo", (purchase with { PreviousCost = 0, UnitCost = 10 }).VariationLabel);
        Assert.Equal("↑ +13.6%", (purchase with { PreviousCost = 220, UnitCost = 250 }).VariationLabel);
        Assert.Equal("↓ -5.0%", (purchase with { PreviousCost = 100, UnitCost = 95 }).VariationLabel);
        Assert.Equal(1.01m, (purchase with { Quantity = .5m, UnitCost = 2.01m }).Total);
    }
}
