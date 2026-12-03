using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Turnos y cortes de caja contra SQL Server.
/// </summary>
/// <remarks>
/// <para>
/// Lo que se prueba aquí es lo que la vista previa no podía tener: que el
/// esperado sale de los cobros de verdad sellados con el turno, que el corte
/// congela lo que había, que solo hay una caja abierta aunque dos recepciones
/// abran a la vez, y que un corte no se guarda sobre un turno que cambió
/// mientras se contaba.
/// </para>
/// <para>
/// Solo cabe un turno abierto por propiedad y la base se comparte entre
/// clases, así que cada prueba empieza cerrando el que hubiera.
/// </para>
/// </remarks>
[Collection(SqlCollection.Name)]
public sealed class CashShiftStoreSqlTests(SqlTestDatabase database)
{
    private static readonly Guid Property = SeedIds.Property;
    private static readonly CashStaffCard Reception = new(SeedIds.Reception.ToString(), "Recepción");
    private static readonly CashStaffCard Management = new(SeedIds.Management.ToString(), "Gerencia");

    // ─────────────────────────────── apertura ───────────────────────────────

    /// <summary>
    /// Un doble clic en «Abrir turno» abre uno.
    /// </summary>
    [Fact]
    public async Task Opening_twice_with_the_same_command_opens_one_shift()
    {
        await CloseOpenShiftsAsync();
        var command = Guid.NewGuid();

        var first = await OpenAsync(500m, command);
        var second = await OpenAsync(500m, command);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, await OpenShiftCountAsync());
    }

    /// <summary>
    /// Con una caja abierta no se abre otra.
    /// </summary>
    [Fact]
    public async Task A_second_shift_cannot_open_while_one_is_open()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(500m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenAsync(300m));

        Assert.Contains("Ya hay un turno abierto", error.Message);
        Assert.Equal(1, await OpenShiftCountAsync());
    }

    /// <summary>
    /// Dos recepciones abriendo a la vez: el índice filtrado deja una caja.
    /// </summary>
    /// <remarks>
    /// Las dos pasan la comprobación con la tabla sin turno abierto. La que
    /// guarda segunda choca con <c>UX_CashShifts_OneOpen</c> y se entera con un
    /// mensaje, en vez de abrir una segunda caja que partiría los cobros.
    /// </remarks>
    [Fact]
    public async Task Two_receptions_opening_at_once_leave_one_open_shift()
    {
        await CloseOpenShiftsAsync();

        var otherOpensFirst = new BeforeSaveInterceptor(() => OpenAsync(800m));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OpenAsync(500m, interceptors: [otherOpensFirst]));

        Assert.Contains("Otra recepción acaba de abrir", error.Message);
        Assert.Equal(1, await OpenShiftCountAsync());
    }

    // ──────────────────────────────── esperado ────────────────────────────────

    /// <summary>
    /// El esperado sale de los cobros sellados con el turno, por canal.
    /// </summary>
    /// <remarks>
    /// Un cobro en efectivo sin sello —cobrado sin caja abierta— no cuenta:
    /// no se sabe en qué caja está. Stripe no se teclea y se cuenta por la
    /// ventana del turno.
    /// </remarks>
    [Fact]
    public async Task The_expected_figures_come_from_payments_stamped_with_the_shift()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(500m);
        var stay = await TestStays.CheckedInAsync(database);

        await PayAsync(stay.Id, PaymentProvider.Cash, 300m);
        await PayAsync(stay.Id, PaymentProvider.Cash, 50m, PaymentType.Refund);
        await PayAsync(stay.Id, PaymentProvider.Transfer, 200m);
        await PayAsync(stay.Id, PaymentProvider.PosTerminal, 400m);
        await PayAsync(stay.Id, PaymentProvider.Stripe, 150m);
        await PayAsync(stay.Id, PaymentProvider.Cash, 999m, stamp: false);

        var live = await ActiveAsync();

        Assert.Equal(shift.Id, live.Id);
        Assert.Equal(300m, live.CashReceipts);
        Assert.Equal(50m, live.CashRefunds);
        Assert.Equal(200m, Bank(live, CashBankMethod.Transfer));
        Assert.Equal(400m, Bank(live, CashBankMethod.Pos));
        Assert.Equal(150m, Bank(live, CashBankMethod.Stripe));
        Assert.Equal(500m + 300m - 50m - live.Outflows.Sum(o => o.Amount), live.ExpectedCash);
    }

    /// <summary>
    /// Un pedido cobrado en efectivo al entregarlo entra en la caja abierta.
    /// </summary>
    /// <remarks>
    /// Es el cuarto sitio que escribe en <c>core.Payments</c> desde recepción,
    /// y el que más fácil se olvida porque no vive en Pagos.
    /// </remarks>
    [Fact]
    public async Task A_service_order_collected_in_cash_lands_in_the_open_shift()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(0m);
        var stay = await TestStays.CheckedInAsync(database);

        CareCatalogItem[] catalog = [new("food:1", "Desayuno continental", 120, CareCategory.Food, "Cocina", "Carta")];
        var draft = new CareOrderDraft { StayId = stay.Id, Billing = CareBilling.OnDelivery, Quantities = new() { ["food:1"] = 2 } };

        await using (var db = database.CreateContext())
        {
            var orders = new GuestOrderStore(db, new SilentBroadcaster(), TimeProvider.System, NullLogger<GuestOrderStore>.Instance);
            var order = await orders.CreateAsync(Property, stay, Guid.NewGuid(), catalog, draft, ServiceOrderChannel.Phone, SeedIds.Reception);
            await orders.AdvanceAsync(Property, stay, order.Id, CareState.Received, false, SeedIds.Reception);
            await orders.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, true, SeedIds.Reception,
                new CareCollection(PaymentProvider.Cash, null));
        }

        Assert.Equal(240m, (await ActiveAsync()).CashReceipts);
    }

    // ──────────────────────────────── salidas ────────────────────────────────

    /// <summary>
    /// No puede salir más efectivo del que debería haber.
    /// </summary>
    [Fact]
    public async Task An_outflow_cannot_take_more_cash_than_the_drawer_holds()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(200m);
        var onHand = (await ActiveAsync()).ExpectedCash;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutflowAsync(shift.Id, "Retiro a gerencia", onHand + 1m));

        var ok = await OutflowAsync(shift.Id, "Retiro a gerencia", 150m);
        var live = await ActiveAsync();

        Assert.Contains(live.Outflows, o => o.Id == ok.Id && !o.IsSupplyPurchase && o.Amount == 150m);
        Assert.Equal(onHand - 150m, live.ExpectedCash);
    }

    /// <summary>
    /// Una compra de Insumos en efectivo resta de la caja sin copiarse.
    /// </summary>
    /// <remarks>
    /// Se lee de <c>ops.SupplyMovements</c>, su única fuente. Si se copiara a
    /// <c>ops.CashOutflows</c> habría dos filas del mismo dinero.
    /// </remarks>
    [Fact]
    public async Task A_cash_supply_purchase_is_an_outflow_read_from_its_movement()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(1000m);
        var movement = await PurchaseSuppliesInCashAsync(unitCost: 35m, quantity: 4m);

        var live = await ActiveAsync();

        var outflow = Assert.Single(live.Outflows, o => o.Id == movement);
        Assert.True(outflow.IsSupplyPurchase);
        Assert.Equal(140m, outflow.Amount);

        await using var db = database.CreateContext();
        Assert.False(await db.CashOutflows.AnyAsync(o => o.Id == movement));
    }

    // ──────────────────────────────── cortes ────────────────────────────────

    /// <summary>
    /// El Z congela los importes y cierra la caja.
    /// </summary>
    /// <remarks>
    /// Un cobro posterior no reescribe el corte firmado, y como ya no hay caja
    /// abierta, se queda sin sello en vez de colarse en un turno cerrado.
    /// </remarks>
    [Fact]
    public async Task A_final_cut_freezes_the_figures_and_closes_the_shift()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(500m);
        var stay = await TestStays.CheckedInAsync(database);
        await PayAsync(stay.Id, PaymentProvider.Cash, 300m);

        var draft = await DraftAsync(CashCutKind.Final);
        var expected = (await ActiveAsync()).ExpectedCash;
        Count(draft, expected);
        draft.ReceiverId = Management.Id;
        draft.RetainedFloat = 500m;

        var cut = await SaveAsync(draft);

        await PayAsync(stay.Id, PaymentProvider.Cash, 75m);

        var snapshot = await SnapshotAsync();
        var stored = Assert.Single(snapshot.History, c => c.Id == cut.Id);

        Assert.Null(snapshot.Active);
        Assert.Equal(CashCutKind.Final, stored.Kind);
        Assert.StartsWith("Z-", stored.Code);
        Assert.Equal(expected, stored.Shift.ExpectedCash);
        Assert.Equal(300m, stored.Shift.CashReceipts);
        Assert.Equal(0m, stored.Difference);
        Assert.Equal("Gerencia", stored.ReceivedBy?.Name);

        await using var db = database.CreateContext();
        var row = await db.CashShifts.SingleAsync(s => s.Id == shift.Id);
        Assert.Equal(CashShiftStatus.Closed, row.Status);
        Assert.NotNull(row.ClosedAtUtc);
        Assert.Null((await db.Payments.Where(p => p.BookingId == stay.Id).OrderByDescending(p => p.PaidAtUtc).FirstAsync()).CashShiftId);
    }

    /// <summary>
    /// Guardar el mismo arqueo dos veces deja un corte.
    /// </summary>
    [Fact]
    public async Task Saving_the_same_cut_twice_returns_one_cut()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(100m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.RetainedFloat = 0m;

        var first = await SaveAsync(draft);
        var second = await SaveAsync(draft);

        Assert.Equal(first.Id, second.Id);

        await using var db = database.CreateContext();
        Assert.Equal(1, await db.CashCuts.CountAsync(c => c.CommandId == draft.CommandId));
    }

    /// <summary>
    /// Si entra una salida mientras se cuenta, el corte no se guarda.
    /// </summary>
    /// <remarks>
    /// El corte habría congelado un esperado sin esa salida. El
    /// <c>RowVersion</c> del turno lo impide y quien contaba vuelve a contar con
    /// el dato bueno; no queda ningún corte a medias.
    /// </remarks>
    [Fact]
    public async Task A_cut_crossed_by_an_outflow_is_not_saved()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(1000m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.RetainedFloat = 0m;

        var outflowMeanwhile = new BeforeSaveInterceptor(() => OutflowAsync(shift.Id, "Retiro a gerencia", 100m));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SaveAsync(draft, interceptors: [outflowMeanwhile]));

        Assert.Contains("Alguien más registró", error.Message);

        await using var db = database.CreateContext();
        Assert.False(await db.CashCuts.AnyAsync(c => c.CommandId == draft.CommandId));
        Assert.Equal(CashShiftStatus.Open, (await db.CashShifts.SingleAsync(s => s.Id == shift.Id)).Status);
    }

    /// <summary>
    /// Dos cierres Z a la vez cierran la caja una vez.
    /// </summary>
    [Fact]
    public async Task Two_final_cuts_at_once_close_the_shift_once()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(300m);
        var expected = (await ActiveAsync()).ExpectedCash;

        var mine = await DraftAsync(CashCutKind.Final);
        var theirs = await DraftAsync(CashCutKind.Final);

        foreach (var draft in new[] { mine, theirs })
        {
            Count(draft, expected);
            draft.ReceiverId = Management.Id;
            draft.RetainedFloat = 0m;
        }

        var otherClosesFirst = new BeforeSaveInterceptor(() => SaveAsync(theirs));

        await Assert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(mine, interceptors: [otherClosesFirst]));

        await using var db = database.CreateContext();
        Assert.Equal(1, await db.CashCuts.CountAsync(c => c.CashShiftId == shift.Id && c.Type == CashCutType.Final));
    }

    /// <summary>
    /// El PIN no se guarda, y quien contó sin ser la sesión queda como declarado.
    /// </summary>
    /// <remarks>
    /// No hay directorio de personal con PIN contra el que verificar. Un
    /// ticket que dijera «contó Gerencia» como hecho comprobado mentiría.
    /// </remarks>
    [Fact]
    public async Task Someone_else_counting_is_recorded_as_declared_and_the_pin_is_dropped()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(0m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.RetainedFloat = 0m;
        draft.CountedById = Management.Id;
        draft.CounterPin = "1234";

        var cut = await SaveAsync(draft);

        Assert.Equal("", draft.CounterPin);
        Assert.Equal(CashCutRules.DeclaredIdentity, cut.IdentitySource);
        Assert.Equal("Gerencia", cut.CountedBy.Name);
        Assert.Equal("Recepción", cut.RecordedBy.Name);
    }

    /// <summary>
    /// El fondo que se propone al abrir es el que dejó el último Z.
    /// </summary>
    [Fact]
    public async Task The_suggested_opening_float_is_what_the_last_final_cut_left()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(700m);
        var draft = await DraftAsync(CashCutKind.Final);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.ReceiverId = Management.Id;
        draft.RetainedFloat = 650m;
        draft.Notes = "Se retiran 50 a gerencia.";
        await SaveAsync(draft);

        await using var db = database.CreateContext();
        var store = Store(db);

        Assert.Equal(650m, await store.SuggestedOpeningFloatAsync(Property));
    }

    // ──────────────────────────────── apoyo ────────────────────────────────

    private CashShiftStore Store(AppDbContext db) =>
        new(db, TimeProvider.System, NullLogger<CashShiftStore>.Instance);

    /// <summary>Cierra a mano la caja que dejara otra prueba.</summary>
    private async Task CloseOpenShiftsAsync()
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;

        await db.CashShifts.Where(s => s.Status == CashShiftStatus.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, CashShiftStatus.Closed).SetProperty(x => x.ClosedAtUtc, now));
    }

    private async Task<int> OpenShiftCountAsync()
    {
        await using var db = database.CreateContext();
        return await db.CashShifts.CountAsync(s => s.PropertyId == Property && s.Status == CashShiftStatus.Open);
    }

    private async Task<CashShiftRow> OpenAsync(decimal openingFloat, Guid? command = null, IInterceptor[]? interceptors = null)
    {
        await using var db = database.CreateContext(interceptors ?? []);
        return await Store(db).OpenAsync(Property, command ?? Guid.NewGuid(), openingFloat, Reception);
    }

    private async Task<CashOutflowRow> OutflowAsync(Guid shiftId, string concept, decimal amount)
    {
        await using var db = database.CreateContext();
        return await Store(db).RegisterOutflowAsync(Property, shiftId, Guid.NewGuid(), concept, amount, Reception);
    }

    private async Task<CashShiftSnapshot> SnapshotAsync()
    {
        await using var db = database.CreateContext();
        return await Store(db).GetSnapshotAsync(Property);
    }

    private async Task<CashShiftRow> ActiveAsync() =>
        (await SnapshotAsync()).Active ?? throw new InvalidOperationException("No hay turno abierto.");

    private async Task<CashCutDraft> DraftAsync(CashCutKind kind)
    {
        await using var db = database.CreateContext();
        return await Store(db).CreateDraftAsync(Property, kind, SeedIds.Reception);
    }

    private async Task<CashCutRow> SaveAsync(CashCutDraft draft, IInterceptor[]? interceptors = null)
    {
        await using var db = database.CreateContext(interceptors ?? []);
        return await Store(db).SaveCutAsync(Property, draft, Reception);
    }

    /// <summary>Un cobro de recepción, sellado con la caja abierta como lo hacen los servicios.</summary>
    private async Task PayAsync(Guid bookingId, PaymentProvider provider, decimal amount,
        PaymentType type = PaymentType.Balance, bool stamp = true)
    {
        await using var db = database.CreateContext();

        db.Payments.Add(new E.Payment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            BookingId = bookingId,
            Provider = provider,
            PaymentType = type,
            Amount = amount,
            Currency = "MXN",
            Status = PaymentStatus.Succeeded,
            RecordedByUserId = SeedIds.Reception,
            PaidAtUtc = DateTime.UtcNow,
            CashShiftId = stamp ? await CashShiftStamp.ForAsync(db, Property, provider) : null
        });

        await db.SaveChangesAsync();
    }

    private async Task<Guid> PurchaseSuppliesInCashAsync(decimal unitCost, decimal quantity)
    {
        await using var db = database.CreateContext();
        var item = await db.SupplyItems.Where(i => i.PropertyId == Property).OrderBy(i => i.Name).FirstAsync();

        var movement = new E.SupplyMovement
        {
            Id = Guid.CreateVersion7(),
            PropertyId = Property,
            SupplyItemId = item.Id,
            Type = StockMovementType.Entry,
            AtUtc = DateTime.UtcNow,
            Before = item.Stock,
            After = item.Stock + quantity,
            Area = StockArea.Reception,
            Reference = "TEST",
            StaffUserId = SeedIds.Reception,
            StaffName = "Recepción",
            ItemName = item.Name,
            ItemSku = item.Sku,
            ItemCategory = item.Category,
            ItemMeasure = item.Measure,
            PurchaseUnitCost = unitCost,
            Payment = StockPayment.Cash
        };

        item.Stock += quantity;
        db.SupplyMovements.Add(movement);
        await db.SaveChangesAsync();

        return movement.Id;
    }

    /// <summary>Llena el desglose con billetes y monedas que suman justo <paramref name="amount"/>.</summary>
    private static void Count(CashCutDraft draft, decimal amount)
    {
        var left = amount;

        foreach (var d in draft.Denominations.OrderByDescending(d => d.Value))
        {
            d.Quantity = (int)Math.Floor(left / d.Value);
            left -= d.Quantity * d.Value;
        }

        Assert.Equal(0m, left);
    }

    private static decimal Bank(CashShiftRow shift, CashBankMethod method) =>
        shift.Banks.Single(b => b.Method == method).Expected;

    private sealed class SilentBroadcaster : IChatBroadcaster
    {
        public IDisposable Subscribe(Func<ChatEvent, bool> filter, Func<ChatEvent, Task> handler) =>
            throw new NotSupportedException();

        public Task PublishAsync(ChatEvent chatEvent) => Task.CompletedTask;
    }
}
