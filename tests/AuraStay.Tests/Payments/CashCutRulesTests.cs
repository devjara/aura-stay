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
    /// Solo la sesión está comprobada; cualquier otro que contó es declarado.
    /// </summary>
    [Fact]
    public void Only_the_session_user_counts_as_verified()
    {
        var me = Guid.NewGuid().ToString();

        Assert.Equal(CashCutRules.SessionIdentity, CashCutRules.IdentitySource(me, me));
        Assert.Equal(CashCutRules.DeclaredIdentity, CashCutRules.IdentitySource(Guid.NewGuid().ToString(), me));
    }
}
