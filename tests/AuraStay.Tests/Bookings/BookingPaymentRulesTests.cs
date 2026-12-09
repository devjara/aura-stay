using AuraStay.Tests.Support.Fixtures;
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

    [Fact]
    public async Task The_store_blocks_unpaid_entry_and_outstanding_exit_until_payments_are_registered()
    {
        var store = new BookingMockService();
        var template = store.Snapshot.First(b => b.Status == BookingStatus.Confirmed && b.Total > 100m);
        var booking = await store.CreateAsync(template with { Payments = [], CheckIn = store.Today, CheckOut = store.Today.AddDays(template.Nights) });
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.TransitionAsync(booking.Id, BookingStatus.CheckedIn));
        Assert.Equal(BookingStatus.Confirmed, (await store.FindByIdAsync(booking.Id))!.Status);
        await store.RegisterPaymentAsync(booking.Id, 100m, PaymentMethod.Transfer, null);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.TransitionAsync(booking.Id, BookingStatus.CheckedIn));
        Assert.Equal(BookingStatus.Confirmed, (await store.FindByIdAsync(booking.Id))!.Status);
        await store.RegisterPaymentAsync(booking.Id, booking.Total - 100m, PaymentMethod.Transfer, null);
        Assert.Equal(BookingStatus.CheckedIn, (await store.TransitionAsync(booking.Id, BookingStatus.CheckedIn))!.Status);
        Assert.Equal(BookingStatus.CheckedOut, (await store.TransitionAsync(booking.Id, BookingStatus.CheckedOut))!.Status);
    }

    [Fact]
    public async Task An_existing_in_house_booking_with_debt_cannot_check_out_until_settled()
    {
        var store = new BookingMockService();
        var template = store.Snapshot.First(b => b.Total > 100m);
        var booking = await store.CreateAsync(template with { Status = BookingStatus.CheckedIn, Payments = [], CheckIn = store.Today, CheckOut = store.Today.AddDays(template.Nights) });
        await store.RegisterPaymentAsync(booking.Id, 100m, PaymentMethod.Transfer, null);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.TransitionAsync(booking.Id, BookingStatus.CheckedOut));
        Assert.Equal(BookingStatus.CheckedIn, (await store.FindByIdAsync(booking.Id))!.Status);
        await store.RegisterPaymentAsync(booking.Id, booking.Total - 100m, PaymentMethod.Transfer, null);
        Assert.Equal(BookingStatus.CheckedOut, (await store.TransitionAsync(booking.Id, BookingStatus.CheckedOut))!.Status);
    }
}
