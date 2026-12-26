using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>El check-in se da desde el día de llegada, no antes.</summary>
public sealed class BookingArrivalDayTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    [Theory]
    [InlineData(BookingStatus.CheckedIn, 1, true)]
    [InlineData(BookingStatus.CheckedIn, 50, true)]
    [InlineData(BookingStatus.CheckedIn, 0, false)]
    [InlineData(BookingStatus.CheckedIn, -1, false)]
    [InlineData(BookingStatus.CheckedOut, 1, false)]
    [InlineData(BookingStatus.Confirmed, 1, false)]
    [InlineData(BookingStatus.Cancelled, 1, false)]
    public void Only_the_arrival_waits_for_its_day(BookingStatus target, int daysAhead, bool blocked) =>
        Assert.Equal(blocked, BookingDateRules.ArrivalError(target, Today.AddDays(daysAhead), Today) is not null);

    /// <summary>El aviso dice qué día llega, para no tener que buscarlo.</summary>
    [Fact]
    public void The_notice_names_the_arrival_day() =>
        Assert.StartsWith("La reserva llega el 14 de febrero de 2027.", BookingDateRules.ArrivalError(BookingStatus.CheckedIn, new(2027, 2, 14), Today));
}
