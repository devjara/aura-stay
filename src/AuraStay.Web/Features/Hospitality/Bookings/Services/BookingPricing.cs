using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// El único sitio donde una cotización se convierte en el dinero de una
/// reserva.
/// </summary>
/// <remarks>
/// <para>
/// Son dos cuentas distintas que tienen que dar lo mismo: el motor cotiza
/// noche a noche para el modal, y <see cref="Booking"/> recalcula el folio a
/// partir de tarifa, noches y porcentajes. Mientras los datos vivían en
/// memoria, que no coincidieran solo despintaba una pantalla. Desde que
/// <see cref="BookingService"/> escribe esos importes en
/// <c>core.Bookings</c>, la diferencia es lo que se le cobra al huésped.
/// </para>
/// <para>
/// Por eso el traslado está aquí y no escrito a mano dentro del modal: es un
/// método que la prueba puede llamar. Comprobarlo con una copia del
/// constructor del modal no probaría nada, porque el día que al modal se le
/// olvide un campo la copia seguiría en verde.
/// </para>
/// </remarks>
public static class BookingPricing
{
    /// <summary>
    /// Copia a la reserva lo que la cotización acaba de decidir.
    /// </summary>
    /// <param name="draft">La reserva con todo lo demás ya puesto.</param>
    /// <param name="quote">Lo que el motor cotizó y el usuario aceptó.</param>
    /// <param name="coupon">
    /// El cupón ya resuelto contra la base, o <c>null</c> si no se aplicó
    /// ninguno. Aquí no se decide si vale: eso lo sabe el store, que es quien
    /// ve la vigencia y los usos.
    /// </param>
    /// <param name="taxRate">
    /// El impuesto con el que se cotizó, en fracción. Viaja con la cotización
    /// porque <see cref="Booking.Taxes"/> se recalcula con él: si la reserva se
    /// quedara con su 16 % por defecto y la propiedad cobrara otro, el modal y
    /// el folio guardado no valdrían lo mismo.
    /// </param>
    public static Booking WithQuote(
        this Booking draft,
        PricingQuote quote,
        Coupon? coupon,
        decimal taxRate) =>
        draft with
        {
            RatePerNight = quote.RatePerNight,

            // El subtotal del motor, no el que saldría de multiplicar la
            // tarifa promedio: con recargo de fin de semana los dos difieren
            // en céntimos, y el que vale es el que se le enseñó al huésped.
            RoomSubtotal = quote.RoomSubtotal,

            CouponCode = coupon is null ? null : InputSanitizer.Code(coupon.Code, 24),

            CouponPercent = coupon?.Percent ?? 0m,

            // El descuento por estancia larga viaja aparte del cupón porque no
            // tiene cupón que lo nombre. Sin él, la cotización que se acaba de
            // aceptar y la reserva que se guarda no valen lo mismo.
            LongStayPercent = BookingQuoteEngine.LongStayPercentFor(quote.Nights),

            // Lo que se cobra cada noche y qué regla lo puso. Sin esto la
            // reserva guardaba la tarifa promedio en todas las noches con
            // «Tarifa Base», aunque una temporada hubiera fijado el precio.
            NightRates = quote.NightRates,

            TaxRate = taxRate
        };
}
