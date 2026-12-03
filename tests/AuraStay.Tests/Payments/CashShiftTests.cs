using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

public sealed class CashShiftTests
{
    private static readonly CashStaffCard Session = new("session-user", "Usuario de recepción");
    private static async Task<(CashShiftMockService Store, CashShiftSnapshot Snapshot, CashCutDraft Draft)> ReadyAsync(CashCutKind kind = CashCutKind.Final)
    {
        var store = new CashShiftMockService();
        var snapshot = await store.GetSnapshotAsync(Session);
        var draft = await store.CreateDraftAsync(kind);
        // 4150: el fondo más cobros, menos reembolsos y las dos salidas.
        draft.Denominations.Single(x => x.Value == 1000).Quantity = 2;
        draft.Denominations.Single(x => x.Value == 500).Quantity = 4;
        draft.Denominations.Single(x => x.Value == 100).Quantity = 1;
        draft.Denominations.Single(x => x.Value == 20).Quantity = 2;
        draft.Denominations.Single(x => x.Value == 10).Quantity = 1;
        draft.ReceiverId = "ana";
        return (store, snapshot, draft);
    }
    [Fact]
    public async Task Seeded_history_reconciles_denominations_and_preserves_bank_discrepancies()
    {
        var snapshot = await new CashShiftMockService().GetSnapshotAsync(Session);
        Assert.Equal(3, snapshot.History.Count);
        Assert.All(snapshot.History, cut =>
        {
            Assert.Equal(11, cut.Denominations.Count);
            Assert.Equal(cut.CountedCash, cut.Denominations.Sum(x => x.Subtotal));
            Assert.NotEqual(cut.CountedBy.StaffId, cut.ReceivedBy!.StaffId);
            Assert.All(cut.Shift.Outflows, x => Assert.False(string.IsNullOrWhiteSpace(x.RegisteredBy.Name)));
        });
        Assert.Equal(6725m, snapshot.History[0].CountedCash);
        Assert.Equal(195m, snapshot.History[0].CoinTotal);
        Assert.Equal(0m, snapshot.History[0].Difference);
        Assert.Equal(-50m, snapshot.History[1].Difference);
        Assert.Equal(20m, snapshot.History[1].Banks.Single(x => x.Method == CashBankMethod.Pos).Difference);
    }
    [Fact]
    public async Task Final_cut_freezes_the_count_closes_the_shift_and_retries_without_duplication()
    {
        var (store, _, draft) = await ReadyAsync();
        draft.CounterPin = "1234";
        var saved = await store.SaveAsync(draft);
        Assert.Equal(4150m, saved.CountedCash);
        Assert.Equal(3150m, saved.Withdrawal);
        Assert.Equal(Session.Id, saved.RecordedBy.StaffId);
        Assert.Equal("", draft.CounterPin);
        draft.Denominations[0].Quantity = 500;
        Assert.Equal(4150m, saved.CountedCash);
        Assert.Same(saved, await store.SaveAsync(draft));
        var after = await store.GetSnapshotAsync(Session);
        Assert.Null(after.Active);
        Assert.Equal(4, after.History.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateDraftAsync(CashCutKind.Final));
    }
    [Fact]
    public async Task Partial_cut_keeps_the_shift_and_cash_unchanged_and_allows_no_receiver()
    {
        var (store, before, draft) = await ReadyAsync(CashCutKind.Partial);
        draft.ReceiverId = "";
        var saved = await store.SaveAsync(draft);
        var after = await store.GetSnapshotAsync(Session);
        Assert.Null(saved.ReceivedBy);
        Assert.Equal(before.Active, after.Active);
        Assert.Equal(4150m, after.Active!.ExpectedCash);
        Assert.NotNull(await store.CreateDraftAsync(CashCutKind.Final));
    }
    [Theory]
    [InlineData("cash")]
    [InlineData("transfer")]
    [InlineData("pos")]
    public async Task Every_manual_discrepancy_requires_a_reason_and_a_rejection_changes_nothing(string channel)
    {
        var (store, before, draft) = await ReadyAsync();
        if (channel == "cash") draft.Denominations[0].Quantity++;
        if (channel == "transfer") draft.TransferConfirmed -= 1;
        if (channel == "pos") draft.PosConfirmed += 1;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft));
        var rejected = await store.GetSnapshotAsync(Session);
        Assert.Equal(before.Active, rejected.Active);
        Assert.Equal(before.History.Count, rejected.History.Count);
        draft.Notes = "Comprobantes pendientes de revisión por gerencia.";
        var saved = await store.SaveAsync(draft);
        Assert.Equal(draft.Notes, saved.Notes);
    }
    [Theory]
    [InlineData("receiver")]
    [InlineData("same-person")]
    [InlineData("negative-count")]
    [InlineData("duplicate-denomination")]
    [InlineData("negative-bank")]
    [InlineData("fractional-cents")]
    [InlineData("excess-float")]
    [InlineData("pin")]
    public async Task Invalid_closing_data_is_rejected_before_saving(string scenario)
    {
        var (store, _, draft) = await ReadyAsync();
        draft.Notes = "Revisión de prueba.";
        switch (scenario)
        {
            case "receiver": draft.ReceiverId = ""; break;
            case "same-person": draft.ReceiverId = draft.CountedById; break;
            case "negative-count": draft.Denominations[0].Quantity = -1; break;
            case "duplicate-denomination": draft.Denominations.Add(new(1000, true)); break;
            case "negative-bank": draft.TransferConfirmed = -1; break;
            case "fractional-cents": draft.PosConfirmed = 10.001m; break;
            case "excess-float": draft.RetainedFloat = draft.CountedCash + 1; break;
            case "pin": draft.CounterPin = "abcd"; break;
        }
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync(draft));
        Assert.Equal(3, (await store.GetSnapshotAsync(Session)).History.Count);
    }
    [Fact]
    public async Task Declared_counter_and_session_operator_are_distinct_audit_fields_and_the_pin_is_discarded()
    {
        var (store, _, draft) = await ReadyAsync();
        draft.CountedById = "carlos";
        draft.CounterPin = "0123";
        var cut = await store.SaveAsync(draft);
        Assert.Equal("Carlos Ruiz", cut.CountedBy.Name);
        Assert.Equal(Session.Id, cut.RecordedBy.StaffId);
        Assert.Contains("sin verificación", cut.IdentitySource);
        Assert.Equal("", draft.CounterPin);
        Assert.All(cut.Banks.Where(x => x.Automatic), bank => Assert.Equal(bank.Expected, bank.Confirmed));
    }
}
