using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using Xunit;

namespace AuraStay.Tests.Availability;

/// <summary>La ventana de fechas y la familia de cada unidad, sin base.</summary>
public sealed class AvailabilityFilterTests
{
    [Fact]
    public void The_window_moves_one_window_at_a_time()
    {
        var filter = new AvailabilityFilter { Anchor = new DateOnly(2026, 11, 24), Size = WindowSize.Week };

        Assert.Equal(new DateOnly(2026, 12, 1), filter.Shift(1).Anchor);
        Assert.Equal(new DateOnly(2026, 11, 17), filter.Shift(-1).Anchor);

        Assert.Equal(new DateOnly(2026, 11, 30), filter.LastDay);
        Assert.Equal(new DateOnly(2026, 12, 1), filter.EndExclusive);
    }

    [Theory]
    [InlineData("Cabaña Marea", UnitFamily.Cabin)]
    [InlineData("Suite Aura", UnitFamily.Suite)]
    [InlineData("Villa Arena", UnitFamily.Villa)]
    [InlineData("Loft Salina", UnitFamily.Other)]
    public void The_family_is_derived_from_the_unit(string name, UnitFamily expected)
    {
        var unit = new BookingSeed().Units.First(u => u.Name == name);

        Assert.Equal(expected, unit.Family());
    }
}
