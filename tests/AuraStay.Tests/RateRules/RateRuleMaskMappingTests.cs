using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// El puente entre la máscara de días del modelo de vista
/// (<see cref="RuleDays"/>) y la de la tabla
/// (<see cref="D.RuleDaysMask"/>).
/// </summary>
public class RateRuleMaskMappingTests
{
    public static TheoryData<RuleDays, D.RuleDaysMask> EquivalentDays() => new()
    {
        { RuleDays.None, D.RuleDaysMask.None },
        { RuleDays.Monday, D.RuleDaysMask.Monday },
        { RuleDays.Tuesday, D.RuleDaysMask.Tuesday },
        { RuleDays.Wednesday, D.RuleDaysMask.Wednesday },
        { RuleDays.Thursday, D.RuleDaysMask.Thursday },
        { RuleDays.Friday, D.RuleDaysMask.Friday },
        { RuleDays.Saturday, D.RuleDaysMask.Saturday },
        { RuleDays.Sunday, D.RuleDaysMask.Sunday },
        { RuleDays.All, D.RuleDaysMask.All }
    };

    [Theory]
    [MemberData(nameof(EquivalentDays))]
    public void Every_day_has_the_same_value_in_both_masks(RuleDays model, D.RuleDaysMask row)
    {
        Assert.Equal((byte)row, (byte)model);
    }

    [Theory]
    [MemberData(nameof(EquivalentDays))]
    public void A_round_trip_preserves_the_value(RuleDays model, D.RuleDaysMask row)
    {
        var toRow = (D.RuleDaysMask)(byte)model;
        var backToModel = (RuleDays)(byte)toRow;

        Assert.Equal(row, toRow);
        Assert.Equal(model, backToModel);
    }

    /// <summary>
    /// Los dos atajos del formulario, que son máscaras compuestas y no un bit.
    /// </summary>
    [Fact]
    public void The_form_shortcuts_add_up_the_bits_they_name()
    {
        Assert.Equal(
            (byte)(D.RuleDaysMask.Friday | D.RuleDaysMask.Saturday | D.RuleDaysMask.Sunday),
            (byte)RuleDays.FridayToSunday);

        Assert.Equal(
            (byte)(D.RuleDaysMask.Monday | D.RuleDaysMask.Tuesday
                 | D.RuleDaysMask.Wednesday | D.RuleDaysMask.Thursday),
            (byte)RuleDays.MondayToThursday);
    }

    /// <summary>
    /// <c>All</c> son los siete días y nada más, en las dos.
    /// </summary>
    [Fact]
    public void All_is_exactly_the_seven_days()
    {
        Assert.Equal(0b0111_1111, (byte)RuleDays.All);
        Assert.Equal(0b0111_1111, (byte)D.RuleDaysMask.All);
    }

    /// <summary>
    /// El bit 0 es el lunes en las dos, que es la suposición de fondo.
    /// </summary>
    [Fact]
    public void Bit_zero_is_Monday_and_not_Sunday()
    {
        Assert.Equal(1, (byte)RuleDays.Monday);
        Assert.Equal(1, (byte)D.RuleDaysMask.Monday);
        Assert.Equal(1, (byte)D.RuleDaysMaskExtensions.Of(DayOfWeek.Monday));

        Assert.Equal(64, (byte)RuleDays.Sunday);
        Assert.Equal(64, (byte)D.RuleDaysMask.Sunday);
        Assert.Equal(64, (byte)D.RuleDaysMaskExtensions.Of(DayOfWeek.Sunday));
    }

    /// <summary>
    /// Los siete días de .NET caen en el bit que les toca, uno por uno.
    /// </summary>
    [Theory]
    [InlineData(DayOfWeek.Monday, 1)]
    [InlineData(DayOfWeek.Tuesday, 2)]
    [InlineData(DayOfWeek.Wednesday, 4)]
    [InlineData(DayOfWeek.Thursday, 8)]
    [InlineData(DayOfWeek.Friday, 16)]
    [InlineData(DayOfWeek.Saturday, 32)]
    [InlineData(DayOfWeek.Sunday, 64)]
    public void Every_dotnet_day_falls_on_its_own_bit(DayOfWeek day, int expected)
    {
        Assert.Equal(expected, (byte)D.RuleDaysMaskExtensions.Of(day));

        var onlyThatDay = (RuleDays)expected;
        Assert.True(onlyThatDay.Includes(day));
    }
}
