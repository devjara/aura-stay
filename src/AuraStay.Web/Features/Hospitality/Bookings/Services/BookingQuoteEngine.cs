using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Pricing.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// La tarifa de una noche tal como se cotizó: importe y regla que la fijó.
/// </summary>
/// <param name="RuleName">
/// El nombre de la regla ganadora, o <see cref="BookingQuoteEngine.BaseRateName"/>
/// si ninguna aplicaba. Va a <c>core.BookingNightlyRates.AppliedRuleName</c>.
/// </param>
public sealed record QuotedNight(DateOnly Date, decimal Rate, string RuleName);

/// <summary>Cotización calculada. La UI la muestra; nunca la edita a mano.</summary>
public sealed record PricingQuote(
    int Nights,
    decimal RatePerNight,
    decimal RoomSubtotal,
    decimal AddonsTotal,
    decimal Discount,
    decimal Taxes,
    decimal Total)
{
    public static readonly PricingQuote Empty = new(0, 0m, 0m, 0m, 0m, 0m, 0m);

    public bool IsValid => Nights > 0;

    /// <summary>
    /// El desglose noche a noche que suma <see cref="RoomSubtotal"/>.
    /// </summary>
    public IReadOnlyList<QuotedNight> NightRates { get; init; } = [];
}

/// <summary>
/// Cotiza el alta de una reserva con las reglas de tarifa de la propiedad.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye a <c>PricingEngineMock</c>, que cobraba un <c>+25 %</c> fijo los
/// viernes y sábados y no miraba <c>core.RateRules</c>: para la misma estancia
/// el simulador de tarifas decía un precio y el alta guardaba otro, y cambiar
/// una regla no cambiaba lo que se cobraba.
/// </para>
/// <para>
/// <b>Cada noche la resuelve <see cref="PricingSimulator.Contenders"/></b>, el
/// mismo criterio que enseña el simulador de <c>/hospitality/pricing</c>:
/// mayor prioridad, a igual prioridad la más reciente, y fuera las reglas que
/// piden más noches de las que tiene la estancia. Un solo criterio para las
/// dos pantallas es lo que garantiza que lo simulado y lo cobrado coincidan.
/// </para>
/// <para>
/// Estático y puro: recibe las reglas ya leídas. El servidor lo vuelve a
/// llamar al guardar para comprobar que las tarifas no cambiaron entre la
/// cotización y el alta.
/// </para>
/// </remarks>
public static class BookingQuoteEngine
{
    /// <summary>Lo que se anota en una noche que no cubre ninguna regla.</summary>
    public const string BaseRateName = "Tarifa Base";

    /// <summary>
    /// El descuento por estancia larga que corresponde a esas noches.
    /// </summary>
    /// <remarks>
    /// Sigue siendo una constante del código, no una columna: 8 % desde siete
    /// noches. Se conserva tal cual estaba para no cambiar precios sin que lo
    /// decida gerencia; pasarlo a la propiedad o a las reglas es una decisión
    /// pendiente, anotada en la bitácora.
    /// </remarks>
    public static decimal LongStayPercentFor(int nights) => nights >= 7 ? 8m : 0m;

    /// <summary>
    /// Las tarifas noche a noche de una estancia.
    /// </summary>
    /// <param name="checkOut">Exclusivo: quien se va el 12 no durmió el 12.</param>
    public static IReadOnlyList<QuotedNight> NightsFor(
        IReadOnlyList<RateRule> rules,
        Unit unit,
        DateOnly checkIn,
        DateOnly checkOut)
    {
        var nights = checkOut.DayNumber - checkIn.DayNumber;
        if (nights <= 0)
            return [];

        var lines = new List<QuotedNight>(nights);
        for (var i = 0; i < nights; i++)
        {
            var night = checkIn.AddDays(i);
            var winner = PricingSimulator.Contenders(rules, unit.Name, night, nights).FirstOrDefault();
            lines.Add(winner is null
                ? new QuotedNight(night, unit.BaseRate, BaseRateName)
                : new QuotedNight(night, winner.RatePerNight, winner.Name));
        }

        return lines;
    }

    public static PricingQuote Quote(
        IReadOnlyList<RateRule> rules,
        Unit? unit,
        DateOnly? checkIn,
        DateOnly? checkOut,
        IReadOnlyList<BookingAddon> addons,
        decimal couponPercent,
        decimal taxRate)
    {
        if (unit is null || checkIn is null || checkOut is null)
            return PricingQuote.Empty;

        var lines = NightsFor(rules, unit, checkIn.Value, checkOut.Value);
        if (lines.Count == 0)
            return PricingQuote.Empty;

        var roomSubtotal = Math.Round(lines.Sum(l => l.Rate), 2);
        var ratePerNight = Math.Round(roomSubtotal / lines.Count, 2);

        var longStayPercent = LongStayPercentFor(lines.Count);
        var discount = Math.Round(roomSubtotal * ((longStayPercent + couponPercent) / 100m), 2);

        var addonsTotal = addons.Sum(a => a.Total);
        var taxableBase = roomSubtotal - discount + addonsTotal;
        var taxes = Math.Round(taxableBase * taxRate, 2);

        return new PricingQuote(
            lines.Count,
            ratePerNight,
            roomSubtotal,
            addonsTotal,
            discount,
            taxes,
            taxableBase + taxes)
        {
            NightRates = lines
        };
    }
}
