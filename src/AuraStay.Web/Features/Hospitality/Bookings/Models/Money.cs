using System.Globalization;
using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Formato monetario para el slice. Los usos existentes conservan MXN;
/// las pantallas que conocen la divisa de la propiedad la indican explícitamente.
/// </summary>
public static class Money
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>Importe con símbolo y sin decimales: $2,999.</summary>
    public static string Format(decimal amount) => amount.ToString("C0", Culture);

    /// <summary>Importe con decimales, para desgloses financieros.</summary>
    public static string FormatExact(decimal amount) => amount.ToString("C2", Culture);

    public static string Format(decimal amount, string currency) => amount.ToString("C0", CurrencyFormatting.Culture(currency));

    public static string FormatExact(decimal amount, string currency) => amount.ToString("C2", CurrencyFormatting.Culture(currency));
}
