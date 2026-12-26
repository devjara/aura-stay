using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Bookings;

public sealed class BookingPaymentRulesTests
{
    [Theory]
    [InlineData(BookingStatus.CheckedIn, 0, 1000, true)]
    [InlineData(BookingStatus.CheckedIn, -10, 1000, true)]
    [InlineData(BookingStatus.CheckedIn, 100, 1000, true)]
    [InlineData(BookingStatus.CheckedIn, 999.99, 1000, true)]
    [InlineData(BookingStatus.CheckedIn, 1000, 1000, false)]
    [InlineData(BookingStatus.CheckedIn, 1100, 1000, false)]
    [InlineData(BookingStatus.CheckedIn, 0, 0, false)]
    [InlineData(BookingStatus.CheckedOut, 0, 0, false)]
    [InlineData(BookingStatus.CheckedOut, 0, 1000, true)]
    [InlineData(BookingStatus.CheckedOut, 100, 1000, true)]
    [InlineData(BookingStatus.CheckedOut, 999.99, 1000, true)]
    [InlineData(BookingStatus.CheckedOut, 1000, 1000, false)]
    [InlineData(BookingStatus.CheckedOut, 1100, 1000, false)]
    [InlineData(BookingStatus.Confirmed, 0, 1000, false)]
    [InlineData(BookingStatus.Cancelled, 0, 1000, false)]
    public void Arrival_and_departure_require_the_balance_to_be_settled(BookingStatus target, double paid, double total, bool blocked)
        => Assert.Equal(blocked, BookingPaymentRules.TransitionError(target, (decimal)paid, (decimal)total) is not null);
}
