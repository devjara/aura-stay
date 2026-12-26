using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Hospitality;

/// <summary>El almacén contra SQL Server. Cada prueba trabaja con un insumo suyo y deshace lo que escribe.</summary>
[Collection(SqlCollection.Name)]
public sealed class SupplyServiceSqlTests(SqlTestDatabase database)
{
    private const string Author = "Andrea Operadora";
    private readonly RecordedStaffAlerts _alerts = new();

    [Fact]
    public async Task An_entry_clears_the_exhausted_alert_and_records_its_author_and_balance()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 0);
        var before = await store.GetSnapshotAsync();

        await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Entry, 20));

        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Kpis.ExhaustedItems - 1, after.Kpis.ExhaustedItems);
        var movement = Assert.Single(after.Movements, x => x.ItemId == item.Id);
        Assert.Equal(Author, movement.Staff);
        Assert.Equal(0m, movement.Before);
        Assert.Equal(20m, movement.After);
        Assert.Equal(SupplyArea.Purchase, movement.Area);
    }

    [Theory]
    [InlineData(SupplyMovementKind.Exit, 11)]
    [InlineData(SupplyMovementKind.Entry, 0)]
    [InlineData(SupplyMovementKind.Exit, 0)]
    [InlineData(SupplyMovementKind.Entry, -1)]
    [InlineData(SupplyMovementKind.Count, -1)]
    [InlineData(SupplyMovementKind.Count, 10)]
    public async Task An_impossible_movement_changes_neither_stock_nor_history(SupplyMovementKind kind, int quantity)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 10);
        var before = (await store.GetSnapshotAsync()).Movements.Count;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(item, kind, quantity)));

        var after = await store.GetSnapshotAsync();
        Assert.Equal(item, after.Items.Single(x => x.Id == item.Id));
        Assert.Equal(before, after.Movements.Count);
    }

    /// <summary>Gastar lo último que queda se permite, y avisa de que se agotó.</summary>
    [Fact]
    public async Task An_exit_can_consume_the_exact_remaining_stock()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 10);

        var after = await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Exit, 10));

        Assert.Equal(0m, after.Stock);
        Assert.True(after.Exhausted);
        Assert.Contains((await store.GetSnapshotAsync()).Movements, x => x.ItemId == item.Id && x.Delta == -10);
        Assert.Single(_alerts.Raised, x => x.RelatedId == item.Id);
    }

    [Fact]
    public async Task A_physical_count_sets_the_total_instead_of_adding_to_it_and_can_be_zero()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 3);

        var one = await store.RegisterMovementAsync(Move(item, SupplyMovementKind.Count, 1));
        Assert.Equal(1m, one.Stock);
        Assert.Contains((await store.GetSnapshotAsync()).Movements, x => x.ItemId == item.Id && x.Delta == -2);
        Assert.Equal(0m, (await store.RegisterMovementAsync(Move(one, SupplyMovementKind.Count, 0))).Stock);
    }

    [Fact]
    public async Task Fractional_quantities_are_allowed_for_kilograms_but_not_pieces()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var coffee = await ItemAsync(store, stock: 3, SupplyUnit.Kilogram);
        var soap = await ItemAsync(store, stock: 3);

        Assert.Equal(2.875m, (await store.RegisterMovementAsync(Move(coffee, SupplyMovementKind.Exit, .125m))).Stock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(coffee, SupplyMovementKind.Entry, .0001m)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(soap, SupplyMovementKind.Exit, .5m)));
    }

    [Fact]
    public async Task A_stale_form_cannot_apply_the_same_movement_twice()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 3);
        var entry = Move(item, SupplyMovementKind.Entry, 1);
        await store.RegisterMovementAsync(entry);
        entry.PurchaseUnitCost = 400;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(entry));

        var after = await store.GetSnapshotAsync();
        Assert.Equal(4m, after.Items.Single(x => x.Id == item.Id).Stock);
        Assert.Equal(20m, after.Items.Single(x => x.Id == item.Id).UnitCost);
        Assert.Single(after.Purchases, x => x.ItemId == item.Id);
    }

    [Fact]
    public async Task Deactivation_preserves_the_full_history_and_blocks_new_movements_until_reactivation()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 10);
        var count = (await store.GetSnapshotAsync()).Movements.Count;

        await store.SetActiveAsync(item.Id, item.Version, false);
        var inactive = (await store.GetSnapshotAsync()).Items.Single(x => x.Id == item.Id);
        Assert.Equal(item.Stock, inactive.Stock);
        Assert.Equal(count, (await store.GetSnapshotAsync()).Movements.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(Move(inactive, SupplyMovementKind.Entry, 1)));

        var draft = SupplyDraft.From(inactive);
        draft.Stock = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft));

        await store.SetActiveAsync(inactive.Id, inactive.Version, true);
        Assert.True((await store.GetSnapshotAsync()).Items.Single(x => x.Id == item.Id).Active);
    }

    [Fact]
    public async Task A_new_opening_stock_and_an_editor_correction_both_leave_audit_movements()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var sku = await store.GetNextSkuAsync();
        var item = await store.SaveAsync(new() { Name = "Servilletas", CategoryId = SupplyTags.Cleaning.Id, Sku = sku, Unit = SupplyUnit.Package, Stock = 10, Minimum = 2 });
        Assert.Equal(sku, item.Sku);
        Assert.NotEqual(sku, await store.GetNextSkuAsync());

        var draft = SupplyDraft.From(item);
        draft.Stock = 7;
        await store.SaveAsync(draft);

        var movements = (await store.GetSnapshotAsync()).Movements.Where(x => x.ItemId == item.Id).ToArray();
        Assert.Equal(2, movements.Length);
        Assert.Contains(movements, x => x.Before == 0 && x.After == 10 && x.Kind == SupplyMovementKind.Entry);
        Assert.Contains(movements, x => x.Kind == SupplyMovementKind.Count && x.Delta == -3);
    }

    /// <summary>Cambiar el nombre o el costo del insumo no reescribe lo que ya pasó.</summary>
    [Fact]
    public async Task Later_edits_do_not_rewrite_movements_or_purchases()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await store.RegisterMovementAsync(Move(await ItemAsync(store, stock: 1), SupplyMovementKind.Entry, 2));
        var before = await store.GetSnapshotAsync();

        var draft = SupplyDraft.From(item);
        draft.Name = "Otro nombre";
        draft.UnitCost = 999;
        await store.SaveAsync(draft);

        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Movements, after.Movements);
        Assert.Equal(before.Purchases, after.Purchases);

        draft = SupplyDraft.From(after.Items.Single(x => x.Id == item.Id));
        draft.Unit = SupplyUnit.Liter;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft));
    }

    [Fact]
    public async Task Sku_uniqueness_includes_inactive_items_and_is_case_insensitive()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 1);
        await store.SetActiveAsync(item.Id, item.Version, false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(new() { Name = "Duplicado", CategoryId = SupplyTags.Cleaning.Id, Sku = $" {item.Sku.ToLowerInvariant()} " }));
    }

    [Fact]
    public async Task Entry_and_count_reasons_are_mandatory_and_unknown_unit_destinations_are_rejected()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 5);
        var request = Move(item, SupplyMovementKind.Entry, 1);
        request.Reference = " ";
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request));
        request.Kind = SupplyMovementKind.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request));

        request = Move(item, SupplyMovementKind.Exit, 1);
        request.Area = SupplyArea.Units;
        request.DestinationUnit = "Unidad inexistente";
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(request));

        request.DestinationUnit = (await store.GetUnitsAsync())[0];
        await store.RegisterMovementAsync(request);
        Assert.Contains((await store.GetSnapshotAsync()).Movements, x => x.ItemId == item.Id && x.DestinationUnit == request.DestinationUnit);
    }

    [Fact]
    public async Task An_entry_updates_stock_cost_purchase_and_monthly_totals_together()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 5);
        var before = await store.GetSnapshotAsync();
        var entry = Move(item, SupplyMovementKind.Entry, 2);
        entry.PurchaseUnitCost = 300;

        var updated = await store.RegisterMovementAsync(entry);

        var after = await store.GetSnapshotAsync();
        var purchase = Assert.Single(after.Purchases, x => x.ItemId == item.Id);
        Assert.Equal(7m, updated.Stock);
        Assert.Equal(300m, updated.UnitCost);
        Assert.Equal(item.UnitCost, purchase.PreviousCost);
        Assert.Equal(600m, purchase.Total);
        Assert.Equal(before.Kpis.MonthlySpend + 600, after.Kpis.MonthlySpend);
        Assert.Equal(before.Kpis.MonthlyCash + 600, after.Kpis.MonthlyCash);
        Assert.Equal(before.Kpis.MonthlyIncreases + 1, after.Kpis.MonthlyIncreases);
        Assert.Equal(after.Items.Where(x => x.Active).Sum(x => x.Stock * (x.UnitCost ?? 0)), after.Kpis.WarehouseValue);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000001)]
    [InlineData(1.001)]
    public async Task Invalid_purchase_costs_leave_every_ledger_unchanged(decimal cost)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var item = await ItemAsync(store, stock: 5);
        var before = await store.GetSnapshotAsync();
        var entry = Move(item, SupplyMovementKind.Entry, 1);
        entry.PurchaseUnitCost = cost;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RegisterMovementAsync(entry));

        var after = await store.GetSnapshotAsync();
        Assert.Equal(before.Items, after.Items);
        Assert.Equal(before.Purchases, after.Purchases);
        Assert.Equal(before.Movements, after.Movements);
    }

    [Fact]
    public async Task Exits_counts_and_opening_balances_do_not_create_purchases()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = Service();
        var before = (await store.GetSnapshotAsync()).Purchases;
        var item = await ItemAsync(store, stock: 5);
        var exit = Move(item, SupplyMovementKind.Exit, 2);
        exit.PurchaseUnitCost = 999;

        var updated = await store.RegisterMovementAsync(exit);
        Assert.Equal(item.UnitCost, updated.UnitCost);
        await store.RegisterMovementAsync(Move(updated, SupplyMovementKind.Count, 0));

        Assert.Equal(before, (await store.GetSnapshotAsync()).Purchases);
    }

    private static SupplyMovementDraft Move(SupplyItemCard item, SupplyMovementKind kind, decimal quantity) => new()
    {
        ItemId = item.Id, ExpectedVersion = item.Version, Kind = kind, Quantity = quantity,
        Area = kind == SupplyMovementKind.Exit ? SupplyArea.Kitchen : kind == SupplyMovementKind.Count ? SupplyArea.Count : SupplyArea.Purchase,
        Reference = "Movimiento de prueba", PurchaseUnitCost = item.UnitCost, Payment = SupplyPayment.Cash
    };

    private static Task<SupplyItemCard> ItemAsync(SupplyService store, decimal stock, SupplyUnit unit = SupplyUnit.Piece) =>
        store.SaveAsync(new() { Name = "Insumo de prueba", CategoryId = SupplyTags.Cleaning.Id, Sku = $"TST-{Guid.NewGuid():N}"[..16], Unit = unit, Stock = stock, Minimum = 0, UnitCost = 20 });

    private SupplyService Service()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin)),
            new Claim(AuthClaims.FullName, Author),
            new Claim(AuthClaims.PropertyId, SeedIds.Property.ToString())
        ], "test"));
        var provider = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider();
        var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } }, provider, NullLogger<PrincipalAccessor>.Instance);
        var factory = new SqlContextFactory(database);

        return new SupplyService(factory, new Tenant(), new SessionUser(principal), principal,
            new AccessGrantCache(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance), TimeProvider.System,
            new SupplyAlertService(factory, _alerts, NullLogger<SupplyAlertService>.Instance), NullLogger<SupplyService>.Instance);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
