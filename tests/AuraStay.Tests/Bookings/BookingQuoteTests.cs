using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// Que la reserva que se guarda valga lo mismo que la cotización que se
/// aceptó.
/// </summary>
/// <remarks>
/// <para>
/// Son dos cuentas distintas y tienen que dar lo mismo: <c>PricingEngineMock</c>
/// cotiza noche a noche para el modal, y el modelo <see cref="Booking"/>
/// recalcula el folio a partir de tarifa, noches y porcentajes. Mientras los
/// datos vivían en memoria, que no coincidieran solo despintaba una pantalla.
/// Desde que <c>BookingService</c> escribe esos importes en
/// <c>core.Bookings</c>, la diferencia se convierte en lo que se le cobra al
/// huésped.
/// </para>
/// <para>
/// Esto cazó un fallo real: el borrador llevaba el porcentaje del cupón pero no
/// el de estancia larga, así que una reserva de siete noches se cotizaba con un
/// 8 % de descuento y se guardaba sin él.
/// </para>
/// </remarks>
public class BookingQuoteTests
{
    private static readonly PricingEngineMock Engine = new();

    private static readonly Unit Loft = new("Loft Salina", "Loft", 1_700m, MaxAdults: 2);

    /// <summary>Lunes, para que el +25 % de viernes y sábado caiga dentro.</summary>
    private static readonly DateOnly Monday = new(2026, 3, 9);

    /// <summary>
    /// Los cupones tal y como el store los entrega: ya resueltos.
    /// </summary>
    /// <remarks>
    /// El motor ya no guarda tabla de cupones. La vigencia y los usos los
    /// filtra <c>BookingService</c> contra <c>core.PromoCodes</c>, así que
    /// aquí solo hace falta el porcentaje.
    /// </remarks>
    private static readonly Dictionary<string, Coupon> Cupones = new()
    {
        ["AURA10"] = new Coupon("AURA10", 10m),
        ["VERANO15"] = new Coupon("VERANO15", 15m),
        ["RESIDENTE20"] = new Coupon("RESIDENTE20", 20m)
    };

    [Theory]
    [InlineData(2, null)]
    [InlineData(6, null)]
    [InlineData(7, null)]
    [InlineData(14, null)]
    [InlineData(3, "AURA10")]
    [InlineData(7, "RESIDENTE20")]
    [InlineData(10, "VERANO15")]
    public void El_borrador_vale_lo_mismo_que_la_cotizacion(int nights, string? coupon)
    {
        var checkIn = Monday;
        var checkOut = Monday.AddDays(nights);

        IReadOnlyList<BookingAddon> addons =
        [
            new("Desayuno buffet", 320m, 2),
            new("Masaje en suite", 1_200m, 1)
        ];

        var cupon = coupon is null ? null : Cupones[coupon];

        var quote = Engine.Quote(Loft, checkIn, checkOut, addons, cupon?.Percent ?? 0m);

        var draft = Borrador(checkIn, checkOut, addons, cupon, quote);

        Assert.Equal(quote.Nights, draft.Nights);
        Assert.Equal(quote.RoomSubtotal, draft.RoomSubtotal);
        Assert.Equal(quote.AddonsTotal, draft.AddonsTotal);
        Assert.Equal(quote.Discount, draft.DiscountAmount);
        Assert.Equal(quote.Taxes, draft.Taxes);
        Assert.Equal(quote.Total, draft.Total);
    }

    /// <summary>
    /// El caso concreto que estaba roto: siete noches sin cupón sí tienen
    /// descuento, y el borrador tiene que llevarlo.
    /// </summary>
    [Fact]
    public void Siete_noches_sin_cupon_llevan_el_descuento_de_estancia_larga()
    {
        var quote = Engine.Quote(Loft, Monday, Monday.AddDays(7), [], couponPercent: 0m);
        var draft = Borrador(Monday, Monday.AddDays(7), [], null, quote);

        Assert.Equal(8m, PricingEngineMock.LongStayPercentFor(7));
        Assert.Equal(8m, draft.LongStayPercent);
        Assert.True(draft.DiscountAmount > 0m);
        Assert.Equal(quote.Total, draft.Total);
    }

    [Fact]
    public void Seis_noches_no_llevan_descuento_de_estancia_larga()
    {
        Assert.Equal(0m, PricingEngineMock.LongStayPercentFor(6));

        var draft = Borrador(
            Monday,
            Monday.AddDays(6),
            [],
            null,
            Engine.Quote(Loft, Monday, Monday.AddDays(6), [], couponPercent: 0m));

        Assert.Equal(0m, draft.LongStayPercent);
        Assert.False(draft.HasNonCouponDiscount);
        Assert.Equal(0m, draft.DiscountAmount);
    }

    /// <summary>
    /// El borrador tal y como lo compone <c>NewBookingModal.SubmitAsync</c>.
    /// </summary>
    /// <remarks>
    /// Los importes los pone <see cref="BookingPricing.WithQuote"/>, que es
    /// <b>la misma llamada que hace el modal</b>. Es lo que da valor a estas
    /// pruebas: con una copia del constructor del modal, el día que allí se
    /// olvidara un campo esto seguiría en verde. Lo que queda escrito a mano
    /// aquí son los datos del huésped, que no son dinero.
    /// </remarks>
    private static Booking Borrador(
        DateOnly checkIn,
        DateOnly checkOut,
        IReadOnlyList<BookingAddon> addons,
        Coupon? coupon,
        PricingQuote quote) => new Booking
        {
            Id = Guid.Empty,
            Code = "",
            Status = BookingStatus.Pending,
            Source = BookingSource.Manual,
            GuestName = "Prueba",
            GuestEmail = "prueba@example.test",
            GuestPhone = "5512345678",
            Adults = 2,
            UnitName = Loft.Name,
            UnitCategory = Loft.Category,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Addons = addons
        }
        .WithQuote(quote, coupon);
}
