using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Hospitality;

/// <summary>
/// Conteos físicos de bodega contra SQL Server.
/// </summary>
/// <remarks>
/// Lo que se prueba es lo que pedía el traspaso: que el conteo cuadrado deje
/// rastro sin crear movimientos, que el lote se aplique entero o nada, y que
/// un reintento o una carrera no dupliquen ajustes. Cada prueba crea sus
/// propios insumos para no tocar los de la semilla ni los de otra prueba.
/// </remarks>
[Collection(SqlCollection.Name)]
public sealed class SupplyCountStoreSqlTests(SqlTestDatabase database)
{
    private static readonly Guid Property = SeedIds.Property;
    private static readonly SupplyCountStaff Reception = new(SeedIds.Reception.ToString(), "Recepción");

    /// <summary>
    /// Un conteo en el que todo cuadró queda registrado sin mover nada.
    /// </summary>
    /// <remarks>
    /// Era lo que se perdía: sin cabecera, un conteo sin diferencias no dejaba
    /// ninguna fila y nadie podía demostrar que la bodega se revisó.
    /// </remarks>
    [Fact]
    public async Task A_square_count_is_audited_without_movements()
    {
        var soap = await ItemAsync(stock: 12m);
        var draft = Draft((soap, 12m, ""));

        var count = await ApplyAsync(draft);

        Assert.Equal(1, count.Reviewed);
        Assert.Equal(0, count.AdjustmentCount);

        await using var db = database.CreateContext();
        Assert.True(await db.SupplyCounts.AnyAsync(c => c.Id == count.Id));
        Assert.False(await db.SupplyMovements.AnyAsync(m => m.SupplyItemId == soap.Id));
        Assert.Equal(12m, (await db.SupplyItems.SingleAsync(i => i.Id == soap.Id)).Stock);
    }

    /// <summary>
    /// Lo que no cuadra se ajusta con un movimiento de conteo que cita el folio.
    /// </summary>
    [Fact]
    public async Task A_difference_adjusts_the_stock_with_a_count_movement()
    {
        var coffee = await ItemAsync(stock: 10m, cost: 280m);
        var towels = await ItemAsync(stock: 40m);
        var draft = Draft((coffee, 7m, "Consumo no registrado"), (towels, 40m, ""));

        var count = await ApplyAsync(draft);

        Assert.Equal(2, count.Reviewed);
        Assert.Equal(1, count.AdjustmentCount);
        Assert.Equal(-840m, count.NetImpact);

        await using var db = database.CreateContext();
        var movement = await db.SupplyMovements.SingleAsync(m => m.SupplyItemId == coffee.Id);
        var item = await db.SupplyItems.SingleAsync(i => i.Id == coffee.Id);
        var line = await db.SupplyCountLines.SingleAsync(l => l.SupplyItemId == coffee.Id);

        Assert.Equal(StockMovementType.Count, movement.Type);
        Assert.Equal(count.Code, movement.Reference);
        Assert.Equal(10m, movement.Before);
        Assert.Equal(7m, movement.After);
        Assert.Equal(7m, item.Stock);
        Assert.Equal(coffee.Version + 1, item.Version);
        Assert.Equal(movement.Id, line.SupplyMovementId);
    }

    /// <summary>
    /// Una partida inválida no deja medio conteo aplicado.
    /// </summary>
    /// <remarks>
    /// La segunda partida no trae motivo. La primera era válida, y aun así no
    /// se ajusta: el lote se valida entero antes de tocar una existencia.
    /// </remarks>
    [Fact]
    public async Task One_invalid_line_leaves_the_whole_count_unapplied()
    {
        var first = await ItemAsync(stock: 5m);
        var second = await ItemAsync(stock: 9m);
        var draft = Draft((first, 4m, "Rotura"), (second, 8m, ""));

        await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(draft));

        await using var db = database.CreateContext();
        Assert.False(await db.SupplyCounts.AnyAsync(c => c.CommandId == draft.CommandId));
        Assert.Equal(5m, (await db.SupplyItems.SingleAsync(i => i.Id == first.Id)).Stock);
        Assert.False(await db.SupplyMovements.AnyAsync(m => m.SupplyItemId == first.Id));
    }

    /// <summary>
    /// Si el insumo cambió desde que se abrió el conteo, no se aplica.
    /// </summary>
    /// <remarks>
    /// La pantalla contó contra un saldo que ya no existe; ajustar contra el
    /// nuevo sería inventar la diferencia.
    /// </remarks>
    [Fact]
    public async Task A_count_against_an_outdated_item_is_rejected()
    {
        var item = await ItemAsync(stock: 20m);
        var draft = Draft((item, 18m, "Merma"));

        await BumpAsync(item.Id, newStock: 25m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(draft));
        Assert.Contains(SupplyRules.VersionConflict, error.Message);

        await using var db = database.CreateContext();
        Assert.Equal(25m, (await db.SupplyItems.SingleAsync(i => i.Id == item.Id)).Stock);
    }

    /// <summary>
    /// Un movimiento que entra mientras se guarda el conteo lo hace fallar entero.
    /// </summary>
    [Fact]
    public async Task A_count_crossed_by_another_movement_writes_nothing()
    {
        var item = await ItemAsync(stock: 30m);
        var draft = Draft((item, 28m, "Merma"));

        var movementMeanwhile = new BeforeSaveInterceptor(() => BumpAsync(item.Id, newStock: 31m));

        await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(draft, [movementMeanwhile]));

        await using var db = database.CreateContext();
        Assert.False(await db.SupplyCounts.AnyAsync(c => c.CommandId == draft.CommandId));
        Assert.Equal(31m, (await db.SupplyItems.SingleAsync(i => i.Id == item.Id)).Stock);
    }

    /// <summary>
    /// El mismo conteo enviado dos veces ajusta una vez.
    /// </summary>
    [Fact]
    public async Task Repeating_a_count_adjusts_once()
    {
        var item = await ItemAsync(stock: 6m);
        var draft = Draft((item, 4m, "Merma"));

        var first = await ApplyAsync(draft);
        var second = await ApplyAsync(draft);

        Assert.Equal(first.Id, second.Id);

        await using var db = database.CreateContext();
        Assert.Equal(1, await db.SupplyMovements.CountAsync(m => m.SupplyItemId == item.Id));
        Assert.Equal(4m, (await db.SupplyItems.SingleAsync(i => i.Id == item.Id)).Stock);
    }

    /// <summary>
    /// El responsable tiene que ser alguien del personal, y el PIN no se guarda.
    /// </summary>
    [Fact]
    public async Task The_counter_must_be_real_staff_and_the_pin_is_dropped()
    {
        var item = await ItemAsync(stock: 3m);

        var stranger = Draft((item, 3m, ""));
        stranger.CounterId = "sample-ana";
        await Assert.ThrowsAsync<InvalidOperationException>(() => ApplyAsync(stranger));

        var draft = Draft((item, 3m, ""));
        draft.CounterId = SeedIds.Management.ToString();
        draft.CounterPin = "1234";

        var count = await ApplyAsync(draft);

        Assert.Equal("", draft.CounterPin);
        Assert.Equal("Gerencia", count.Counter.Name);
        Assert.Equal("Recepción", count.RecordedBy.Name);
    }

    // ──────────────────────────────── apoyo ────────────────────────────────

    private SupplyCountStore Store(AppDbContext db) => new(db, TimeProvider.System, NullLogger<SupplyCountStore>.Instance);

    private async Task<SupplyCountHistoryRow> ApplyAsync(SupplyCountDraft draft, IInterceptor[]? interceptors = null)
    {
        await using var db = database.CreateContext(interceptors ?? []);
        return await Store(db).ApplyAsync(Property, draft, Reception);
    }

    private static SupplyCountDraft Draft(params (SupplyItemCard Item, decimal Counted, string Reason)[] lines) =>
        new()
        {
            CounterId = Reception.Id,
            Lines = [.. lines.Select(l => new SupplyCountLineDraft(l.Item) { Counted = l.Counted, Reason = l.Reason })]
        };

    /// <summary>Un insumo nuevo, solo de esta prueba.</summary>
    private async Task<SupplyItemCard> ItemAsync(decimal stock, decimal? cost = null)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;

        var item = new E.SupplyItem
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            Name = $"Insumo de prueba {Guid.NewGuid():N}"[..30],
            Sku = $"TST-{Guid.NewGuid():N}"[..20],
            Category = StockCategory.Cleaning,
            Measure = StockMeasure.Piece,
            Place = StockPlace.Cleaning,
            Stock = stock,
            Minimum = 1,
            UnitCost = cost,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
            Version = 1
        };

        db.SupplyItems.Add(item);
        await db.SaveChangesAsync();

        return new SupplyItemCard(item.Id, item.Name, item.Sku, SupplyRules.ToView(item.Category), SupplyRules.ToView(item.Measure),
            SupplyRules.ToView(item.Place), item.Stock, item.Minimum, item.UnitCost, item.Supplier, true, item.Version);
    }

    /// <summary>Otro movimiento sobre el insumo, como lo haría el registro normal.</summary>
    private async Task BumpAsync(Guid itemId, decimal newStock)
    {
        await using var db = database.CreateContext();
        var item = await db.SupplyItems.SingleAsync(i => i.Id == itemId);

        item.Stock = newStock;
        item.Version++;
        await db.SaveChangesAsync();
    }
}
