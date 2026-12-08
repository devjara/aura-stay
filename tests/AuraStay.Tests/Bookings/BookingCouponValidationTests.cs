using System.Reflection;
using AuraStay.Web.Features.Hospitality.Bookings;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Bookings;

public sealed class BookingCouponValidationTests
{
    [Theory]
    [InlineData("INVALIDO", 1)]
    [InlineData("AMOR27", 3)]
    public async Task An_unknown_or_ineligible_coupon_cannot_submit_a_booking(string code, int minimumNights)
    {
        var unit = new Unit("Suite", "Suite", 1000m);
        var from = new DateOnly(2027, 2, 14);
        var modal = new TestModal();
        var calls = 0;
        modal.Configure(unit, minimumNights, _ => { calls++; return Task.FromResult(NewBookingModal.CreateOutcome.Failed("No debe ejecutarse.")); });
        var type = typeof(NewBookingModal);
        var draft = type.GetField("_draft", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(modal)!;
        foreach (var (property, value) in new Dictionary<string, object?>
        {
            ["CheckIn"] = from, ["CheckOut"] = from.AddDays(2), ["UnitName"] = unit.Name,
            ["GuestName"] = "Prueba Cupones", ["GuestEmail"] = "coupon@example.test", ["GuestPhone"] = "5512345678",
            ["CouponCode"] = code
        }) draft.GetType().GetProperty(property)!.SetValue(draft, value);
        type.GetField("_quote", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(modal,
            BookingQuoteEngine.Quote([], unit, from, from.AddDays(2), [], 0m, 0.16m, LongStayPolicy.None));
        var invalid = (bool)type.GetProperty("HasInvalidCoupon", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(modal)!;
        Assert.True(invalid);
        await (Task)type.GetMethod("SubmitAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(modal, null)!;
        Assert.Equal(0, calls);
    }

    private sealed class TestModal : NewBookingModal
    {
        public void Configure(Unit unit, int minimumNights, Func<NewBookingResult, Task<CreateOutcome>> onCreate)
        {
            Units = [unit];
            Coupons = [new Coupon("AMOR27", 20m, minimumNights)];
            OnCreate = onCreate;
        }
    }
}
