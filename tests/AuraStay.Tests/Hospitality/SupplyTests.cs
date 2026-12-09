using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Hospitality;

public sealed class SupplyTests
{
    private static (SupplyMockService Store, FakeTimeProvider Clock) Create()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero));
        clock.SetLocalTimeZone(TimeZoneInfo.Local);
        return (new SupplyMockService(["Suite Aura", "Unidad 04"], clock), clock);
    }
    private static SupplyMovementDraft Move(SupplyItemCard item, SupplyMovementKind kind, decimal quantity) => new()
    {
        ItemId = item.Id, ExpectedVersion = item.Version, Kind = kind, Quantity = quantity,
        Area = kind == SupplyMovementKind.Exit ? SupplyArea.Kitchen : kind == SupplyMovementKind.Count ? SupplyArea.Count : SupplyArea.Purchase,
        Reference = "Movimiento de prueba", PurchaseUnitCost = item.UnitCost
    };

    [Fact]
    public async Task The_seed_balances_every_item_and_has_the_required_alerts_and_daily_movements()
    {
        var (store, _) = Create(); var snapshot = await store.GetSnapshotAsync();
        Assert.Equal(12, snapshot.Kpis.ActiveItems);
        Assert.Equal(5, snapshot.Kpis.LowItems);
        Assert.Equal(1, snapshot.Kpis.ExhaustedItems);
        Assert.Equal(3, snapshot.Kpis.EntriesToday); Assert.Equal(5, snapshot.Kpis.ExitsToday);
        Assert.Equal(8, snapshot.Kpis.MovementsToday);
        Assert.All(snapshot.Items, item => Assert.Equal(item.Stock, snapshot.Movements.Where(x => x.ItemId == item.Id).Sum(x => x.Delta)));
    }

    [Fact]
    public async Task Low_stock_includes_zero_once_and_uses_an_inclusive_minimum()
    {
        var (store, _) = Create(); var snapshot = await store.GetSnapshotAsync();
        var equal = snapshot.Items.Single(x => x.Sku == "INS-008");
        Assert.Equal(equal.Stock, equal.Minimum); Assert.True(equal.Low); Assert.False(equal.Exhausted);
        var alerts = snapshot.Items.Where(new SupplyCatalogFilter { State = "alert" }.Matches).ToArray();
        Assert.Equal(snapshot.Kpis.LowItems, alerts.Length);
        Assert.Single(alerts, x => x.Exhausted);
    }

    [Fact]
    public async Task An_entry_clears_the_exhausted_alert_and_records_its_author_and_balance()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items.Single(x => x.Exhausted);
        await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Entry, 20), "Andrea Operadora");
        var snapshot = await store.GetSnapshotAsync();
        Assert.Equal(0, snapshot.Kpis.ExhaustedItems);
        var movement = snapshot.Movements.First();
        Assert.Equal("Andrea Operadora", movement.Staff); Assert.Equal(0m, movement.Before); Assert.Equal(20m, movement.After);
        Assert.Equal(SupplyArea.Purchase, movement.Area);
    }

    [Fact]
    public async Task An_excessive_exit_is_rejected_without_changing_stock_or_history()
    {
        var (store, _) = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, SupplyMovementKind.Exit, item.Stock + 1), "Recepción"));
        var after = await store.GetSnapshotAsync();
        Assert.Equal(item, after.Items[0]); Assert.Equal(before.Movements.Count, after.Movements.Count);
    }

    [Fact]
    public async Task An_exit_can_consume_the_exact_remaining_stock()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0];
        var after = await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Exit, item.Stock), "Recepción");
        Assert.Equal(0m, after.Stock); Assert.True(after.Exhausted);
        Assert.Equal(-item.Stock, (await store.GetSnapshotAsync()).Movements.First().Delta);
    }

    [Theory]
    [InlineData(SupplyMovementKind.Entry, 0)]
    [InlineData(SupplyMovementKind.Exit, 0)]
    [InlineData(SupplyMovementKind.Entry, -1)]
    [InlineData(SupplyMovementKind.Count, -1)]
    public async Task Nonpositive_movements_are_rejected_except_a_zero_physical_count(SupplyMovementKind kind, int quantity)
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, kind, quantity), "Recepción"));
    }

    [Fact]
    public async Task A_physical_count_sets_the_total_instead_of_adding_to_it_and_can_be_zero()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0];
        var after = await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Count, 1), "Recepción");
        Assert.Equal(1m, after.Stock);
        Assert.Equal(-2m, (await store.GetSnapshotAsync()).Movements.First().Delta);
        var empty = await store.RegisterMovementAsync(Move(after, SupplyMovementKind.Count, 0), "Recepción");
        Assert.Equal(0m, empty.Stock);
    }

    [Fact]
    public async Task An_unchanged_count_does_not_create_a_movement()
    {
        var (store, _) = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, SupplyMovementKind.Count, item.Stock), "Recepción"));
        Assert.Equal(before.Movements.Count, (await store.GetSnapshotAsync()).Movements.Count);
    }

    [Fact]
    public async Task Fractional_quantities_are_allowed_for_kilograms_but_not_pieces()
    {
        var (store, _) = Create(); var snapshot = await store.GetSnapshotAsync(); var coffee = snapshot.Items[0];
        var after = await store.RegisterMovementAsync(Move(coffee, SupplyMovementKind.Exit, .125m), "Recepción");
        Assert.Equal(2.875m, after.Stock);
        var soap = snapshot.Items.Single(x => x.Sku == "INS-003");
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(soap, SupplyMovementKind.Exit, .5m), "Recepción"));
    }

    [Fact]
    public async Task A_stale_form_cannot_apply_the_same_exit_twice()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0]; var request = Move(item, SupplyMovementKind.Exit, 1);
        await store.RegisterMovementAsync(request, "Recepción");
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request, "Recepción"));
        Assert.Equal(2m, (await store.GetSnapshotAsync()).Items[0].Stock);
    }

    [Fact]
    public async Task Deactivation_preserves_the_full_history_and_blocks_new_movements_until_reactivation()
    {
        var (store, _) = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0];
        await store.SetActiveAsync(item.Id, item.Version, false);
        var inactive = (await store.GetSnapshotAsync()).Items[0];
        Assert.Equal(item.Stock, inactive.Stock);
        Assert.Equal(before.Movements.Count, (await store.GetSnapshotAsync()).Movements.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(inactive, SupplyMovementKind.Entry, 1), "Recepción"));
        await store.SetActiveAsync(inactive.Id, inactive.Version, true);
        var active = (await store.GetSnapshotAsync()).Items[0];
        Assert.True(active.Active);
        Assert.True(new SupplyCatalogFilter().Matches(active));
    }

    [Fact]
    public async Task A_new_opening_stock_and_an_editor_correction_both_leave_audit_movements()
    {
        var (store, _) = Create();
        var item = await store.SaveAsync(new() { Name = "Servilletas", Sku = await store.GetNextSkuAsync(), Unit = SupplyUnit.Package, Stock = 10, Minimum = 2 }, "Gerencia");
        Assert.Equal("INS-013", item.Sku);
        Assert.Contains((await store.GetSnapshotAsync()).Movements, x => x.ItemId == item.Id && x.Before == 0 && x.After == 10 && x.Kind == SupplyMovementKind.Entry);
        var draft = SupplyDraft.From(item); draft.Stock = 7;
        await store.SaveAsync(draft, "Gerencia");
        Assert.Contains((await store.GetSnapshotAsync()).Movements, x => x.ItemId == item.Id && x.Kind == SupplyMovementKind.Count && x.Delta == -3);
    }

    [Fact]
    public async Task A_metadata_edit_preserves_old_names_in_the_movement_history()
    {
        var (store, _) = Create(); var before = await store.GetSnapshotAsync(); var item = before.Items[0]; var draft = SupplyDraft.From(item);
        draft.Name = "Café de la casa"; draft.Sku = "CAFE-001";
        await store.SaveAsync(draft, "Gerencia");
        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Movements.Count, after.Movements.Count);
        Assert.All(after.Movements.Where(x => x.ItemId == item.Id), x => Assert.Equal(item.Name, x.ItemName));
    }

    [Fact]
    public async Task A_unit_with_existing_movements_cannot_be_reinterpreted_as_another_measure()
    {
        var (store, _) = Create(); var draft = SupplyDraft.From((await store.GetSnapshotAsync()).Items[0]); draft.Unit = SupplyUnit.Liter;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft, "Gerencia"));
    }

    [Fact]
    public async Task Sku_uniqueness_includes_inactive_items_and_is_case_insensitive()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0];
        await store.SetActiveAsync(item.Id, item.Version, false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(new() { Name = "Duplicado", Sku = " ins-001 " }, "Gerencia"));
    }

    [Fact]
    public async Task Entry_and_count_reasons_are_mandatory_and_unknown_unit_destinations_are_rejected()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0]; var request = Move(item, SupplyMovementKind.Entry, 1); request.Reference = " ";
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request, "Recepción"));
        request.Kind = SupplyMovementKind.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request, "Recepción"));
        request = Move(item, SupplyMovementKind.Exit, 1); request.Area = SupplyArea.Units; request.DestinationUnit = "Unidad inexistente";
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request, "Recepción"));
    }

    [Fact]
    public async Task Catalog_filters_combine_supplier_location_stock_and_activation()
    {
        var (store, _) = Create(); var snapshot = await store.GetSnapshotAsync();
        var filter = new SupplyCatalogFilter { Search = "Valle", Category = "Cleaning", State = "alert", Location = "General" };
        Assert.Single(snapshot.Items, filter.Matches);
        var inactive = snapshot.Items[0] with { Active = false };
        Assert.False(new SupplyCatalogFilter().Matches(inactive));
        Assert.True(new SupplyCatalogFilter { IncludeInactive = true }.Matches(inactive));
    }

    [Fact]
    public async Task History_filters_keep_today_separate_from_opening_stock_and_search_the_actor()
    {
        var (store, clock) = Create(); var snapshot = await store.GetSnapshotAsync(); var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        Assert.Equal(8, snapshot.Movements.Count(x => new SupplyHistoryFilter().Matches(x, today)));
        Assert.True(snapshot.Movements.Count(x => new SupplyHistoryFilter { Period = "" }.Matches(x, today)) > 8);
        Assert.All(snapshot.Movements.Where(x => new SupplyHistoryFilter { Search = "Gerencia" }.Matches(x, today)), x => Assert.Equal("Gerencia", x.Staff));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000001)]
    public void Negative_or_excessive_stock_is_invalid(int stock) =>
        Assert.NotNull(SupplyMockService.ValidateItem(new() { Name = "Insumo", Sku = "INS-999", Stock = stock }));

    [Fact]
    public async Task Invalid_precision_empty_actors_and_stock_changes_on_inactive_items_are_rejected()
    {
        var (store, _) = Create(); var item = (await store.GetSnapshotAsync()).Items[0];
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, SupplyMovementKind.Entry, .0001m), "Gerencia"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, SupplyMovementKind.Entry, 1), " "));
        var draft = SupplyDraft.From(item); draft.Active = false; draft.Stock = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft, "Gerencia"));
    }

    [Fact]
    public void Progress_handles_zero_minimum_without_dividing_by_zero()
    {
        var item = new SupplyItemCard(Guid.NewGuid(), "Insumo", "INS-100", SupplyCategory.Food, SupplyUnit.Piece, SupplyLocation.General, 0, 0, null, "");
        Assert.Equal(0, item.Progress);
        Assert.Equal(100, (item with { Stock = 1 }).Progress);
        Assert.Equal(50, (item with { Stock = 5, Minimum = 5 }).Progress);
    }
}
