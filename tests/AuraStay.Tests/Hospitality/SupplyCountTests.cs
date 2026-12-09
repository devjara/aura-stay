using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Xunit;

namespace AuraStay.Tests.Hospitality;

public sealed class SupplyCountTests
{
    private static readonly SupplyCountStaff Counter = new("ana", "Ana López");
    private static readonly SupplyCountStaff Session = new("session", "Operador actual");
    private static SupplyCountDraft Draft(SupplySnapshot snapshot) => new()
    {
        CounterId = Counter.Id, Lines = snapshot.Items.Where(x => x.Active).Select(x => new SupplyCountLineDraft(x)).ToArray()
    };
    [Fact]
    public async Task Example_counts_have_realistic_impact_and_do_not_reapply_their_adjustments()
    {
        var store = new SupplyMockService();
        var before = await store.GetSnapshotAsync();
        var history = await store.GetCountHistoryAsync();
        Assert.Equal(2, history.Count);
        Assert.Equal("CNT-0007", history[0].Code);
        Assert.Equal(-340m, history[0].NetImpact);
        Assert.Equal("Ana López", history[0].Counter.Name);
        Assert.Equal(0m, history[1].NetImpact);
        Assert.Empty(history[1].Adjusted);
        Assert.Equal("Carlos Ruiz", history[1].Counter.Name);
        Assert.Equal(before.Items, (await store.GetSnapshotAsync()).Items);
    }
    [Fact]
    public async Task Applying_a_count_updates_only_differences_and_recalculates_inventory_without_creating_purchases()
    {
        var store = new SupplyMockService();
        var before = await store.GetSnapshotAsync();
        var draft = Draft(before);
        var wine = draft.Lines.Single(x => x.Item.Sku == "INS-009"); wine.Counted = 11; wine.Reason = "Consumo no registrado";
        var water = draft.Lines.Single(x => x.Item.Sku == "INS-002"); water.Counted = 20; water.Reason = "Error de captura";
        var coffee = draft.Lines.Single(x => x.Item.Sku == "INS-001"); coffee.Counted = coffee.Item.Stock;
        var saved = await store.ApplyCountAsync(draft, Counter, Session);
        var after = await store.GetSnapshotAsync();
        Assert.Equal("CNT-0008", saved.Code); Assert.Equal(3, saved.Reviewed); Assert.Equal(2, saved.AdjustmentCount);
        Assert.Equal(-464m, saved.NetImpact);
        Assert.Equal(before.Kpis.WarehouseValue - 464, after.Kpis.WarehouseValue);
        var adjustments = after.Movements.Where(x => x.Reference == saved.Code).ToArray();
        Assert.Equal(2, adjustments.Length);
        Assert.All(adjustments, x => { Assert.Equal(SupplyMovementKind.Count, x.Kind); Assert.Equal(SupplyArea.Count, x.Area); Assert.Equal(Counter.Name, x.Staff); Assert.NotEmpty(x.Notes); });
        Assert.Equal(-3, adjustments.Single(x => x.Sku == "INS-009").Delta);
        Assert.Equal(11, after.Items.Single(x => x.Sku == "INS-009").Stock);
        Assert.Equal(20, after.Items.Single(x => x.Sku == "INS-002").Stock);
        foreach (var item in before.Items.Where(x => x.Id != wine.Item.Id && x.Id != water.Item.Id)) Assert.Equal(item, after.Items.Single(x => x.Id == item.Id));
        Assert.Equal(before.Purchases, after.Purchases);
        Assert.Equal(before.Kpis.MonthlySpend, after.Kpis.MonthlySpend);
    }
    [Fact]
    public async Task An_explicit_zero_exhausts_stock_while_an_empty_input_leaves_it_unchanged()
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync(); var draft = Draft(before);
        var wine = draft.Lines.Single(x => x.Item.Sku == "INS-009"); wine.Counted = 0; wine.Reason = "Rotura / merma";
        await store.ApplyCountAsync(draft, Counter, Session);
        var after = await store.GetSnapshotAsync();
        Assert.True(after.Items.Single(x => x.Id == wine.Item.Id).Exhausted);
        Assert.Equal(before.Kpis.ExhaustedItems + 1, after.Kpis.ExhaustedItems);
        Assert.Equal(before.Items.Single(x => x.Sku == "INS-002"), after.Items.Single(x => x.Sku == "INS-002"));
    }
    [Fact]
    public async Task A_balanced_count_is_audited_without_generating_movements_or_versions()
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync(); var draft = Draft(before);
        foreach (var row in draft.Lines) row.Counted = row.Item.Stock;
        var saved = await store.ApplyCountAsync(draft, Counter, Session);
        var after = await store.GetSnapshotAsync();
        Assert.Equal(12, saved.Reviewed); Assert.Equal(0, saved.AdjustmentCount);
        Assert.Equal(before.Items, after.Items); Assert.Equal(before.Movements, after.Movements);
        Assert.Equal(3, (await store.GetCountHistoryAsync()).Count);
    }
    [Theory]
    [InlineData("negative")]
    [InlineData("fractional-piece")]
    [InlineData("too-many-decimals")]
    [InlineData("missing-reason")]
    [InlineData("too-large")]
    [InlineData("pin")]
    public async Task An_invalid_row_rejects_the_entire_count_before_applying_any_adjustment(string scenario)
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync(); var draft = Draft(before);
        draft.Lines[0].Counted = 2; draft.Lines[0].Reason = "Corrección verificada";
        var row = draft.Lines.Single(x => x.Item.Sku == "INS-002"); row.Counted = 10; row.Reason = "Prueba";
        switch (scenario)
        {
            case "negative": row.Counted = -1; break;
            case "fractional-piece": row.Counted = 10.5m; break;
            case "too-many-decimals": draft.Lines[0].Counted = 2.1234m; break;
            case "missing-reason": row.Reason = " "; break;
            case "too-large": row.Counted = 1000001; break;
            case "pin": draft.CounterPin = "abc"; break;
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ApplyCountAsync(draft, Counter, Session));
        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Items, after.Items); Assert.Equal(before.Movements, after.Movements);
        Assert.Equal(2, (await store.GetCountHistoryAsync()).Count);
    }
    [Fact]
    public async Task A_stale_capture_is_rejected_even_when_its_visible_values_still_look_plausible()
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync(); var draft = Draft(before);
        var row = draft.Lines[0]; row.Counted = 1; row.Reason = "Conteo de bodega";
        await store.RegisterMovementAsync(new() { ItemId = row.Item.Id, ExpectedVersion = row.Item.Version, Kind = SupplyMovementKind.Count, Quantity = 2, Reference = "Otro conteo" }, Session.Name);
        var changed = await store.GetSnapshotAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ApplyCountAsync(draft, Counter, Session));
        Assert.Equal(changed.Items, (await store.GetSnapshotAsync()).Items);
    }
    [Fact]
    public async Task Captures_survive_filters_and_retries_preserve_one_frozen_audit_record()
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync(); var draft = Draft(before);
        var row = draft.Lines.Single(x => x.Item.Sku == "INS-009"); row.Counted = 11; row.Reason = "Consumo no registrado";
        draft.Location = SupplyLocation.Reception.ToString(); draft.WasBlind = true; draft.CounterPin = "0123";
        Assert.Equal(1, draft.CapturedOutsideFilter);
        var saved = await store.ApplyCountAsync(draft, Counter, Session);
        Assert.Equal(Session, saved.RecordedBy); Assert.Equal(Counter, saved.Counter); Assert.True(saved.Blind);
        Assert.Equal("", draft.CounterPin);
        row.Counted = 1; row.Reason = "Cambio posterior";
        Assert.Equal(11, saved.Lines[0].Counted);
        Assert.Same(saved, await store.ApplyCountAsync(draft, Counter, Session));
        Assert.Equal(3, (await store.GetCountHistoryAsync()).Count);
    }
    [Fact]
    public async Task Preview_stock_is_an_independent_copy_and_missing_cost_is_preserved()
    {
        var original = await new SupplyMockService().GetSnapshotAsync();
        var source = original with { Items = original.Items.Select(x => x with { UnitCost = null }).ToArray() };
        var preview = new SupplyMockService(initialSnapshot: source);
        var draft = Draft(await preview.GetSnapshotAsync());
        draft.Lines[0].Counted = 1.125m; draft.Lines[0].Reason = "Diferencia de bodega";
        var saved = await preview.ApplyCountAsync(draft, Counter, Session);
        Assert.Equal(0, saved.NetImpact); Assert.Null(saved.Lines[0].UnitCost);
        Assert.Equal(original.Items[0].Stock, source.Items[0].Stock);
        Assert.NotEqual(source.Items[0].Stock, (await preview.GetSnapshotAsync()).Items[0].Stock);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Empty_or_duplicated_captures_never_create_a_count(bool duplicate)
    {
        var store = new SupplyMockService(); var before = await store.GetSnapshotAsync();
        var row = new SupplyCountLineDraft(before.Items[0]) { Counted = 1, Reason = "Conteo" };
        var draft = new SupplyCountDraft { CounterId = Counter.Id, Lines = duplicate ? [row, row] : [] };
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ApplyCountAsync(draft, Counter, Session));
        Assert.Equal(before.Items, (await store.GetSnapshotAsync()).Items);
        Assert.Equal(2, (await store.GetCountHistoryAsync()).Count);
    }
}
