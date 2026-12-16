using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>
/// Las reglas puras de turnos y cortes: folios, fondos, salidas e identidades.
/// </summary>
public sealed class CashCutRulesTests
{
    /// <summary>
    /// X y Z comparten numeración: el número dice el orden, la letra la clase.
    /// </summary>
    [Fact]
    public void Partial_and_final_cuts_share_one_sequence()
    {
        Assert.Equal("X-0001", CashCutRules.NextCutCode(CashCutKind.Partial, []));
        Assert.Equal("Z-0004", CashCutRules.NextCutCode(CashCutKind.Final, ["X-0001", "Z-0002", "X-0003"]));
    }

    /// <summary>
    /// El turno se numera por día, y cuenta desde el mayor y no desde cuántos hay.
    /// </summary>
    [Fact]
    public void Shift_codes_restart_each_day_and_count_from_the_highest()
    {
        var day = new DateOnly(2026, 12, 3);

        Assert.Equal("T-20261203-01", CashCutRules.NextShiftCode(day, ["T-20261202-04"]));
        Assert.Equal("T-20261203-04", CashCutRules.NextShiftCode(day, ["T-20261203-01", "T-20261203-03"]));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10.005)]
    public void An_invalid_opening_float_is_rejected(double value) =>
        Assert.Throws<InvalidOperationException>(() => CashCutRules.OpeningFloat((decimal)value));

    /// <summary>
    /// Una salida lleva concepto, es positiva y no saca más de lo que hay.
    /// </summary>
    [Fact]
    public void An_outflow_needs_a_concept_a_positive_amount_and_enough_cash()
    {
        Assert.Throws<InvalidOperationException>(() => CashCutRules.Outflow("  ", 100m, 500m));
        Assert.Throws<InvalidOperationException>(() => CashCutRules.Outflow("Retiro", 0m, 500m));
        Assert.Throws<InvalidOperationException>(() => CashCutRules.Outflow("Retiro", 600m, 500m));

        Assert.Equal(("Retiro a gerencia", 500m), CashCutRules.Outflow(" Retiro a gerencia ", 500m, 500m));
    }

    /// <summary>
    /// Si la persona tiene fondo propio, el del hotel no cuenta: igualarlo por casualidad es escribirlo a mano.
    /// </summary>
    [Theory]
    [InlineData(1000d, 1000d, 800d, AuraStay.Web.Common.Domain.CashFloatSource.Personal)]
    [InlineData(800d, null, 800d, AuraStay.Web.Common.Domain.CashFloatSource.Hotel)]
    [InlineData(800d, 1000d, 800d, AuraStay.Web.Common.Domain.CashFloatSource.Manual)]
    [InlineData(650d, null, 800d, AuraStay.Web.Common.Domain.CashFloatSource.Manual)]
    public void The_float_source_follows_who_proposed_the_amount(double amount, double? personal, double hotel,
        AuraStay.Web.Common.Domain.CashFloatSource expected)
    {
        Assert.Equal(expected, CashCutRules.FloatSource((decimal)amount, (decimal?)personal, (decimal)hotel));
    }

    /// <summary>
    /// Se explica solo lo que tiene diferencia, una vez y antes de que gerencia lo revise.
    /// </summary>
    [Fact]
    public void A_cut_can_be_explained_only_once_and_before_review()
    {
        var shift = new CashShiftRow(Guid.NewGuid(), "C-1", new CashAuditStamp("a", "Ana", DateTimeOffset.Now), 100m,
            0m, 0m, [], [new CashBankRow(CashBankMethod.Transfer, 0m, 0m)]);
        var stamp = new CashAuditStamp("a", "Ana", DateTimeOffset.Now);
        var square = new CashCutRow(Guid.NewGuid(), Guid.NewGuid(), "X-1", CashCutKind.Final, shift,
            [new CashDenominationRow(100m, true, 1)], [new CashBankRow(CashBankMethod.Transfer, 0m, 0m)],
            stamp, null, stamp, 0m, "", "PIN");
        var short20 = square with { Denominations = [new CashDenominationRow(80m, true, 1)] };

        Assert.False(square.CanExplain);
        Assert.True(short20.CanExplain);
        Assert.False((short20 with { Notes = "Di mal un cambio." }).CanExplain);
        Assert.False((short20 with { ReviewedBy = stamp }).CanExplain);
    }

    /// <summary>
    /// A ciegas la caja conserva el fondo y las salidas, pero no lo que delataría el esperado.
    /// </summary>
    [Fact]
    public void A_blind_box_hides_receipts_refunds_and_bank_figures()
    {
        var stamp = new CashAuditStamp("1", "Recepción", DateTimeOffset.Now);
        var outflow = new CashOutflowRow(Guid.NewGuid(), DateTimeOffset.Now, "Retiro", 100m, stamp, false);
        var shift = new CashShiftRow(Guid.NewGuid(), "T-20261215-01", stamp, 500m, 800m, 50m, [outflow],
            [new(CashBankMethod.Transfer, 200m, 200m), new(CashBankMethod.Pos, 300m, 300m)]);

        var blind = shift.Blind();

        Assert.False(shift.IsBlind);
        Assert.True(blind.IsBlind);
        Assert.Equal(500m, blind.OpeningFloat);
        Assert.Equal(0m, blind.CashReceipts);
        Assert.Equal(0m, blind.CashRefunds);
        Assert.Single(blind.Outflows);
        Assert.All(blind.Banks, b => Assert.Equal((0m, 0m), (b.Expected, b.Confirmed)));
    }

    /// <summary>
    /// Solo la sesión está comprobada; cualquier otro que contó es declarado.
    /// </summary>
    [Fact]
    public void Only_the_session_user_counts_as_verified()
    {
        var me = Guid.NewGuid().ToString();

        Assert.Equal(CashCutRules.SessionIdentity, CashCutRules.IdentitySource(me, me));
        Assert.Equal(CashCutRules.DeclaredIdentity, CashCutRules.IdentitySource(Guid.NewGuid().ToString(), me));
    }

    /// <summary>
    /// Bandera roja solo en el Z y solo si la diferencia, faltante o sobrante, pasa del tope.
    /// </summary>
    [Theory]
    [InlineData(CashCutKind.Final, 1000, 880, 50, true)]
    [InlineData(CashCutKind.Final, 1000, 1080, 50, true)]
    [InlineData(CashCutKind.Final, 1000, 950, 50, false)]
    [InlineData(CashCutKind.Final, 1000, 1020, 50, false)]
    [InlineData(CashCutKind.Partial, 1000, 500, 50, false)]
    [InlineData(CashCutKind.Final, 1000, 999, 0, true)]
    public void A_final_cut_is_flagged_beyond_the_limit(CashCutKind kind, double expected, double counted, double limit, bool flagged)
    {
        Assert.Equal(flagged, CashCutRules.IsFlagged(kind, (decimal)expected, (decimal)counted, (decimal)limit));
    }

    /// <summary>
    /// Efectivo sin cajita abierta no entraría en ningún corte; lo demás no necesita cajita.
    /// </summary>
    [Fact]
    public void Only_cash_needs_an_open_box()
    {
        Assert.True(CashShiftStamp.MissingCashBox(AuraStay.Web.Common.Domain.PaymentProvider.Cash, null));
        Assert.False(CashShiftStamp.MissingCashBox(AuraStay.Web.Common.Domain.PaymentProvider.Cash, Guid.NewGuid()));
        Assert.False(CashShiftStamp.MissingCashBox(AuraStay.Web.Common.Domain.PaymentProvider.PosTerminal, null));
        Assert.False(CashShiftStamp.MissingCashBox(AuraStay.Web.Common.Domain.PaymentProvider.Transfer, null));
    }
}
