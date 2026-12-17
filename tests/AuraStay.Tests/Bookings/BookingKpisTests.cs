using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>El desglose de la tira de reservas cuadra con sus cifras grandes.</summary>
public sealed class BookingKpisTests
{
    private static readonly DateOnly Today = new(2026, 12, 16);

    /// <summary>
    /// Cada reserva activa cae en un solo grupo: por llegar, en casa o por confirmar;
    /// las canceladas no cuentan en ninguno.
    /// </summary>
    [Fact]
    public void Status_split_adds_up_to_the_active_bookings()
    {
        var kpis = BookingKpis.From(
        [
            Stay(BookingStatus.Confirmed, 3, 1000m),
            Stay(BookingStatus.CheckedIn, -1, 1000m),
            Stay(BookingStatus.Pending, 10, 1000m),
            Stay(BookingStatus.Cancelled, 5, 1000m)
        ], Today, checkInsToday: 0, arrivedToday: 0);

        Assert.Equal(3, kpis.Confirmed);
        Assert.Equal(1, kpis.ConfirmedAhead);
        Assert.Equal(1, kpis.InHouse);
        Assert.Equal(1, kpis.AwaitingConfirmation);
    }

    /// <summary>
    /// El saldo se reparte entre los que están en casa, los que llegan en la semana y
    /// los de después, y los tres suman el total.
    /// </summary>
    [Fact]
    public void Outstanding_balance_splits_by_arrival_and_adds_up()
    {
        var kpis = BookingKpis.From(
        [
            Stay(BookingStatus.CheckedIn, -2, 500m),
            Stay(BookingStatus.Confirmed, 7, 1200m, paid: 200m),
            Stay(BookingStatus.Confirmed, 8, 3000m)
        ], Today, checkInsToday: 0, arrivedToday: 0);

        Assert.Equal(4500m, kpis.OutstandingBalance);
        Assert.Equal(500m, kpis.BalanceInHouse);
        Assert.Equal(1000m, kpis.BalanceArrivingThisWeek);
        Assert.Equal(3000m, kpis.BalanceLater);
    }

    /// <summary>Entre las que deben, se distingue la que no ha dado ni el anticipo.</summary>
    [Fact]
    public void Pending_payment_separates_bookings_without_deposit()
    {
        var kpis = BookingKpis.From(
        [
            Stay(BookingStatus.Confirmed, 4, 1000m),
            Stay(BookingStatus.Confirmed, 4, 1000m, paid: 300m),
            Stay(BookingStatus.Confirmed, 4, 1000m, paid: 1000m)
        ], Today, checkInsToday: 0, arrivedToday: 0);

        Assert.Equal(2, kpis.PendingPayment);
        Assert.Equal(1, kpis.WithoutDeposit);
        Assert.Equal(1, kpis.PartiallyPaid);
    }

    /// <summary>Los que ya llegaron nunca pasan de los esperados, ni los que faltan bajan de cero.</summary>
    [Fact]
    public void Arrivals_today_never_go_negative()
    {
        var kpis = BookingKpis.From([], Today, checkInsToday: 2, arrivedToday: 5);

        Assert.Equal(2, kpis.ArrivedToday);
        Assert.Equal(0, kpis.ExpectedToday);
    }

    private static Booking Stay(BookingStatus status, int arrivesIn, decimal total, decimal paid = 0m) => new()
    {
        Id = Guid.NewGuid(),
        Code = "AB-0001",
        Status = status,
        Source = BookingSource.Manual,
        GuestName = "Prueba",
        GuestEmail = "prueba@example.test",
        GuestPhone = "5512345678",
        Adults = 2,
        UnitName = "Loft",
        UnitCategory = "Suite",
        CheckIn = Today.AddDays(arrivesIn),
        CheckOut = Today.AddDays(arrivesIn + 3),
        RoomSubtotal = total,
        TaxRate = 0m,
        Payments = paid > 0m ? [new BookingPayment(Guid.NewGuid(), Today, paid, PaymentMethod.Cash, null)] : []
    };
}
