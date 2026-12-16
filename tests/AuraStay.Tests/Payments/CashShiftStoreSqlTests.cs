using AuraStay.Tests.Support.Fixtures;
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
[Collection(SqlCollection.Name)]
public sealed class CashShiftStoreSqlTests(SqlTestDatabase database)
{
    private static readonly Guid Property = SeedIds.Property;
    private static readonly CashStaffCard Reception = new(SeedIds.Reception.ToString(), "Recepción");
    private static readonly CashStaffCard Management = new(SeedIds.Management.ToString(), "Gerencia");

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
    /// Con su caja abierta, la misma persona no abre otra.
    /// </summary>
    [Fact]
    public async Task A_second_shift_cannot_open_while_one_is_open()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(500m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => OpenAsync(300m));

        Assert.Contains("Ya tienes tu caja abierta", error.Message);
        Assert.Equal(1, await OpenShiftCountAsync());
    }

    /// <summary>
    /// La misma persona abriendo su caja en dos pantallas a la vez: el índice filtrado deja una.
    /// </summary>
    [Fact]
    public async Task The_same_person_opening_in_two_screens_at_once_leaves_one_open_box()
    {
        await CloseOpenShiftsAsync();

        var otherOpensFirst = new BeforeSaveInterceptor(() => OpenAsync(800m));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OpenAsync(500m, interceptors: [otherOpensFirst]));

        Assert.Contains("se acaba de abrir en otra pantalla", error.Message);
        Assert.Equal(1, await OpenShiftCountAsync());
    }

    /// <summary>
    /// El esperado sale de los cobros sellados con la cajita, por canal. Las pasarelas no son de nadie: no entran.
    /// </summary>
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
        Assert.Equal(0m, Bank(live, CashBankMethod.Stripe));
        Assert.Equal(500m + 300m - 50m - live.Outflows.Sum(o => o.Amount), live.ExpectedCash);
    }

    /// <summary>
    /// Un pedido cobrado en efectivo al entregarlo entra en la caja abierta.
    /// </summary>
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
            var orders = new GuestOrderStore(new SqlContextFactory(database), new SilentBroadcaster(), TimeProvider.System, NullLogger<GuestOrderStore>.Instance);
            var order = await orders.CreateAsync(Property, stay, Guid.NewGuid(), catalog, draft, ServiceOrderChannel.Phone, SeedIds.Reception);
            await orders.AdvanceAsync(Property, stay, order.Id, CareState.Received, false, SeedIds.Reception);
            await orders.AdvanceAsync(Property, stay, order.Id, CareState.InProgress, true, SeedIds.Reception,
                new CareCollection(PaymentProvider.Cash, null));
        }

        Assert.Equal(240m, (await ActiveAsync()).CashReceipts);
    }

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
    /// Una salida por encima del tope no entra sin quien la autorice; con autorización, queda su nombre. El reparto de propinas, que calcula el servidor, no pasa por el tope.
    /// </summary>
    [Fact]
    public async Task An_outflow_beyond_the_limit_needs_an_approver()
    {
        try
        {
            await RulesAsync(new CashRules(50m, 100m, 0m));
            await CloseOpenShiftsAsync();
            var shift = await OpenAsync(1000m);

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                OutflowAsync(shift.Id, "Retiro a gerencia", 300m));
            Assert.Equal(CashCutRules.OutflowApprovalMessage, error.Message);

            await using (var db = database.CreateContext())
            {
                var approved = await Store(db).RegisterOutflowAsync(Property, shift.Id, Guid.NewGuid(), "Retiro a gerencia",
                    300m, Reception, SeedIds.Management);
                Assert.Equal(SeedIds.Management, (await db.CashOutflows.SingleAsync(o => o.Id == approved.Id)).ApprovedByUserId);
            }

            await using (var db = database.CreateContext())
            {
                var tips = await Store(db).RegisterOutflowAsync(Property, shift.Id, Guid.NewGuid(), "Reparto de propinas",
                    200m, Reception, computedByServer: true);
                Assert.Null((await db.CashOutflows.SingleAsync(o => o.Id == tips.Id)).ApprovedByUserId);
            }
        }
        finally
        {
            await ResetRulesAsync();
        }
    }

    /// <summary>
    /// Una compra de Insumos en efectivo resta de la caja sin copiarse.
    /// </summary>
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

    /// <summary>
    /// El Z congela los importes y cierra la caja.
    /// </summary>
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
    /// La cajita la cuenta su dueño; nadie la cuenta por él. El PIN tampoco se guarda.
    /// </summary>
    [Fact]
    public async Task Nobody_counts_someone_elses_box_and_the_pin_is_dropped()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(0m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.RetainedFloat = 0m;
        draft.CountedById = Management.Id;
        draft.CounterPin = "1234";

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(draft));

        Assert.Contains("la cuenta quien la tiene", error.Message);
        Assert.Equal("", draft.CounterPin);
    }

    /// <summary>
    /// El fondo que se propone al abrir es el de la persona; si no tiene uno, el del hotel.
    /// </summary>
    [Fact]
    public async Task The_suggested_float_is_the_persons_own_else_the_hotel_default()
    {
        try
        {
            await RulesAsync(new CashRules(50m, 500m, 800m));
            Assert.Equal(800m, await SuggestedAsync(SeedIds.Reception));

            await SetCashFloatAsync(SeedIds.Reception, 1000m);
            Assert.Equal(1000m, await SuggestedAsync(SeedIds.Reception));
        }
        finally
        {
            await SetCashFloatAsync(SeedIds.Reception, null);
            await ResetRulesAsync();
        }
    }

    /// <summary>
    /// La caja recuerda de dónde salió su fondo: el del hotel, el propio o uno escrito a mano.
    /// </summary>
    [Fact]
    public async Task The_shift_remembers_where_its_float_came_from()
    {
        try
        {
            await RulesAsync(new CashRules(50m, 500m, 800m));

            await CloseOpenShiftsAsync();
            Assert.Equal(CashFloatSource.Hotel, (await OpenAsync(800m)).FloatSource);

            await CloseOpenShiftsAsync();
            await SetCashFloatAsync(SeedIds.Reception, 1000m);
            Assert.Equal(CashFloatSource.Personal, (await OpenAsync(1000m)).FloatSource);

            await CloseOpenShiftsAsync();
            var manual = await OpenAsync(650m);
            Assert.Equal(CashFloatSource.Manual, manual.FloatSource);
            Assert.Equal(CashFloatSource.Manual, (await ActiveAsync()).FloatSource);
        }
        finally
        {
            await CloseOpenShiftsAsync();
            await SetCashFloatAsync(SeedIds.Reception, null);
            await ResetRulesAsync();
        }
    }

    /// <summary>
    /// Cada quien tiene su cajita: dos personas con caja abierta a la vez.
    /// </summary>
    [Fact]
    public async Task Two_people_hold_open_boxes_at_once()
    {
        await CloseOpenShiftsAsync();

        var mine = await OpenAsync(500m);
        var theirs = await OpenAsync(300m, holder: Management);

        Assert.NotEqual(mine.Id, theirs.Id);
        Assert.Equal(2, await OpenShiftCountAsync());
    }

    /// <summary>
    /// Un cobro cae en la cajita de quien lo registra, no en la del compañero.
    /// </summary>
    [Fact]
    public async Task A_payment_lands_in_the_payers_own_box()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(0m);
        await OpenAsync(0m, holder: Management);
        var stay = await TestStays.CheckedInAsync(database);

        await PayAsync(stay.Id, PaymentProvider.Cash, 300m);

        Assert.Equal(300m, (await ActiveAsync()).CashReceipts);

        await using var db = database.CreateContext();
        var theirs = (await Store(db).GetSnapshotAsync(Property, SeedIds.Management)).Active!;
        Assert.Equal(0m, theirs.CashReceipts);
    }

    /// <summary>
    /// Un Z que pasa del tope queda con bandera roja y con el tope de ese momento congelado.
    /// </summary>
    [Fact]
    public async Task A_final_cut_beyond_the_limit_is_flagged_with_the_limit_frozen()
    {
        try
        {
            await RulesAsync(new CashRules(50m, 500m, 0m));
            await CloseOpenShiftsAsync();
            var shift = await OpenAsync(1000m);

            var draft = await DraftAsync(CashCutKind.Final);
            Count(draft, (await ActiveAsync()).ExpectedCash - 120m);
            draft.ReceiverId = Management.Id;
            draft.RetainedFloat = 0m;
            draft.Notes = "Creo que di mal un cambio.";
            var cut = await SaveAsync(draft);

            await using var db = database.CreateContext();
            var row = await db.CashCuts.SingleAsync(c => c.Id == cut.Id);
            Assert.True(row.IsFlagged);
            Assert.Equal(50m, row.DiscrepancyLimit);

            var day = await Store(db).DayAsync(Property, DateOnly.FromDateTime(DateTime.Now));
            var box = Assert.Single(day.Boxes, b => b.ShiftId == shift.Id);
            Assert.Equal(-120m, box.Difference);
            Assert.True(box.IsFlagged);
            Assert.True(box.FlagsThisMonth >= 1);
        }
        finally
        {
            await ResetRulesAsync();
        }
    }

    [Fact]
    public async Task A_difference_within_the_limit_is_not_flagged()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(1000m);

        var draft = await DraftAsync(CashCutKind.Final);
        Count(draft, (await ActiveAsync()).ExpectedCash + 20m);
        draft.ReceiverId = Management.Id;
        draft.RetainedFloat = 0m;
        draft.Notes = "Sobró el cambio de un huésped.";
        var cut = await SaveAsync(draft);

        await using var db = database.CreateContext();
        Assert.False((await db.CashCuts.SingleAsync(c => c.Id == cut.Id)).IsFlagged);
    }

    /// <summary>
    /// Gerencia no ve lo esperado de una cajita abierta: así nadie avisa antes de que cuente.
    /// </summary>
    [Fact]
    public async Task An_open_box_shows_no_expected_figure_to_management()
    {
        await CloseOpenShiftsAsync();
        var shift = await OpenAsync(500m);

        await using var db = database.CreateContext();
        var box = Assert.Single((await Store(db).DayAsync(Property, DateOnly.FromDateTime(DateTime.Now))).Boxes,
            b => b.ShiftId == shift.Id);

        Assert.True(box.IsOpen);
        Assert.Null(box.Expected);
        Assert.Null(box.Difference);
    }

    /// <summary>
    /// A ciegas: el borrador no trae lo que dicen los bancos, y un corte con diferencia se guarda sin motivo.
    /// El resultado llega con el corte guardado.
    /// </summary>
    [Fact]
    public async Task A_blind_draft_starts_empty_and_a_difference_saves_without_notes()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(500m);
        var stay = await TestStays.CheckedInAsync(database);
        await PayAsync(stay.Id, PaymentProvider.Transfer, 200m);

        var draft = await DraftAsync(CashCutKind.Partial);
        Assert.Equal(0m, draft.TransferConfirmed);
        Assert.Equal(0m, draft.PosConfirmed);

        Count(draft, (await ActiveAsync()).ExpectedCash - 30m);
        draft.RetainedFloat = 0m;
        var cut = await SaveAsync(draft);

        Assert.Equal(-30m, cut.Difference);
        Assert.True(cut.HasBankDifference);
        Assert.Equal("", cut.Notes);
    }

    /// <summary>
    /// El motivo lo deja quien contó, una sola vez, después de ver su resultado.
    /// </summary>
    [Fact]
    public async Task Only_the_counter_explains_a_difference_and_only_once()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(500m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash - 10m);
        draft.RetainedFloat = 0m;
        var cut = await SaveAsync(draft);

        await using (var db = database.CreateContext())
        {
            var other = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Store(db).ExplainAsync(Property, cut.Id, "No fui yo", Management));
            Assert.Contains("Solo quien tiene la caja", other.Message);
        }

        await using (var db = database.CreateContext())
            await Store(db).ExplainAsync(Property, cut.Id, "  Di mal un cambio.  ", Reception);

        await using (var db = database.CreateContext())
        {
            Assert.Equal("Di mal un cambio.", (await db.CashCuts.SingleAsync(c => c.Id == cut.Id)).Notes);

            var again = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Store(db).ExplainAsync(Property, cut.Id, "Otra versión", Reception));
            Assert.Contains("ya tiene su explicación", again.Message);
        }
    }

    /// <summary>
    /// Un corte que cuadró no tiene nada que explicar.
    /// </summary>
    [Fact]
    public async Task A_square_cut_has_nothing_to_explain()
    {
        await CloseOpenShiftsAsync();
        await OpenAsync(300m);
        var draft = await DraftAsync(CashCutKind.Partial);
        Count(draft, (await ActiveAsync()).ExpectedCash);
        draft.RetainedFloat = 0m;
        var cut = await SaveAsync(draft);

        await using var db = database.CreateContext();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Store(db).ExplainAsync(Property, cut.Id, "Nada", Reception));

        Assert.Contains("cuadró", error.Message);
    }

    /// <summary>
    /// Revisar una bandera pide nota, no la hace el dueño de la caja y no se revisa dos veces.
    /// </summary>
    [Fact]
    public async Task A_flag_is_reviewed_once_by_someone_else_with_a_note()
    {
        try
        {
            await RulesAsync(new CashRules(10m, 500m, 0m));
            await CloseOpenShiftsAsync();
            await OpenAsync(1000m);

            var draft = await DraftAsync(CashCutKind.Final);
            Count(draft, (await ActiveAsync()).ExpectedCash - 100m);
            draft.ReceiverId = Management.Id;
            draft.RetainedFloat = 0m;
            draft.Notes = "Faltante sin explicar.";
            var cut = await SaveAsync(draft);

            await using (var db = database.CreateContext())
            {
                var store = Store(db);
                await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReviewAsync(Property, cut.Id, "", Management));
                var own = await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReviewAsync(Property, cut.Id, "Todo bien", Reception));
                Assert.Contains("tu propia caja", own.Message);
            }

            await using (var db = database.CreateContext())
                await Store(db).ReviewAsync(Property, cut.Id, "Se habló con ella; repone el viernes.", Management);

            await using (var db = database.CreateContext())
            {
                var row = await db.CashCuts.SingleAsync(c => c.Id == cut.Id);
                Assert.True(row.IsFlagged);
                Assert.Equal("Gerencia", row.ReviewedByName);
                await Assert.ThrowsAsync<InvalidOperationException>(() => Store(db).ReviewAsync(Property, cut.Id, "Otra vez", Management));
            }

            var seen = (await SnapshotAsync()).History.Single(c => c.Id == cut.Id);
            Assert.True(seen.IsFlagged);
            Assert.Equal(10m, seen.DiscrepancyLimit);
            Assert.True(seen.IsReviewed);
            Assert.Equal("Gerencia", seen.ReviewedBy!.Name);
            Assert.Equal("Se habló con ella; repone el viernes.", seen.ReviewNote);
            Assert.False(seen.CanExplain);
        }
        finally
        {
            await ResetRulesAsync();
        }
    }

    [Fact]
    public async Task Rules_with_negative_amounts_are_refused()
    {
        await using var db = database.CreateContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Store(db).SaveRulesAsync(Property, new CashRules(-1m, 500m, 0m)));
    }

    private async Task RulesAsync(CashRules rules)
    {
        await using var db = database.CreateContext();
        await Store(db).SaveRulesAsync(Property, rules);
    }

    private async Task ResetRulesAsync()
    {
        await using var db = database.CreateContext();
        await db.PropertyCashSettings.Where(s => s.PropertyId == Property).ExecuteDeleteAsync();
    }

    private async Task<decimal> SuggestedAsync(Guid holder)
    {
        await using var db = database.CreateContext();
        return await Store(db).SuggestedOpeningFloatAsync(Property, holder);
    }

    private async Task SetCashFloatAsync(Guid userId, decimal? value)
    {
        await using var db = database.CreateContext();
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u.SetProperty(x => x.CashFloat, value));
    }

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

    private async Task<CashShiftRow> OpenAsync(decimal openingFloat, Guid? command = null, IInterceptor[]? interceptors = null,
        CashStaffCard? holder = null)
    {
        await using var db = database.CreateContext(interceptors ?? []);
        return await Store(db).OpenAsync(Property, command ?? Guid.NewGuid(), openingFloat, holder ?? Reception);
    }

    private async Task<CashOutflowRow> OutflowAsync(Guid shiftId, string concept, decimal amount)
    {
        await using var db = database.CreateContext();
        return await Store(db).RegisterOutflowAsync(Property, shiftId, Guid.NewGuid(), concept, amount, Reception);
    }

    private async Task<CashShiftSnapshot> SnapshotAsync()
    {
        await using var db = database.CreateContext();
        return await Store(db).GetSnapshotAsync(Property, SeedIds.Reception);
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
            CashShiftId = stamp ? await CashShiftStamp.ForAsync(db, Property, SeedIds.Reception, provider) : null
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
