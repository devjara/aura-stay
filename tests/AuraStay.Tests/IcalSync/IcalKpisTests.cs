using AuraStay.Web.Features.Hospitality.IcalSync.Models;
using Xunit;

namespace AuraStay.Tests.IcalSync;

/// <summary>Las noches bloqueadas por las OTAs que caen en la ventana de treinta días.</summary>
public sealed class IcalKpisTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);
    private static readonly DateOnly Until = Today.AddDays(IcalKpis.LookaheadDays);

    /// <summary>
    /// Solo cuentan las noches dentro de la ventana: lo que empezó antes de hoy o
    /// termina después del día treinta se recorta, y el fin es exclusivo.
    /// </summary>
    [Theory]
    [InlineData(0, 3, 3)]
    [InlineData(-5, 2, 2)]
    [InlineData(28, 40, 2)]
    [InlineData(-10, 0, 0)]
    [InlineData(30, 35, 0)]
    [InlineData(-3, 45, 30)]
    public void Only_nights_inside_the_window_count(int startOffset, int endOffset, int expected) =>
        Assert.Equal(expected, IcalKpis.NightsWithin(Today.AddDays(startOffset), Today.AddDays(endOffset), Today, Until));
}
