using AuraStay.Web.Features.Hospitality.Availability.Models;
using Xunit;

namespace AuraStay.Tests.Availability;

public sealed class AvailabilityDateWindowTests
{
    [Theory]
    [InlineData(2026, 12, 3, 2025, 12, 1, 2027, 12, 31)]
    [InlineData(2027, 2, 28, 2026, 2, 1, 2028, 2, 29)]
    [InlineData(2028, 1, 31, 2027, 1, 1, 2029, 1, 31)]
    public void Window_includes_complete_boundary_months(int year, int month, int day,
        int minYear, int minMonth, int minDay, int maxYear, int maxMonth, int maxDay)
    {
        var window = AvailabilityDateWindow.Around(new(year, month, day));
        Assert.Equal(new DateOnly(minYear, minMonth, minDay), window.Min);
        Assert.Equal(new DateOnly(maxYear, maxMonth, maxDay), window.Max);
    }

    [Fact]
    public void Extreme_dates_and_ranges_crossing_the_limit_are_rejected()
    {
        var window = AvailabilityDateWindow.Around(new(2026, 12, 3));
        Assert.False(window.Contains(new DateOnly(1900, 1, 1)));
        Assert.False(window.Contains(new DateOnly(2099, 1, 1)));
        Assert.True(window.Contains(new AvailabilityFilter { Anchor = window.Min, Size = WindowSize.Month }));
        Assert.True(window.Contains(new AvailabilityFilter { Anchor = new(2027, 12, 1), Size = (WindowSize)31 }));
        Assert.False(window.Contains(new AvailabilityFilter { Anchor = new(2027, 12, 31), Size = WindowSize.Week }));
        Assert.False(window.Contains(new AvailabilityFilter { Anchor = window.Min.AddDays(-1), Size = WindowSize.Week }));
        Assert.False(window.Contains(new AvailabilityFilter { Anchor = window.Min, Size = (WindowSize)0 }));
    }
}
