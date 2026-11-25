using System.Globalization;

namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Formato monetario único para todo el slice. La cultura está fijada aquí
/// y no en cada componente: cuando el CMS exponga multi-moneda (MXN/USD/EUR),
/// este es el punto a cambiar.
/// </summary>
public static class Money
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>Importe con símbolo y sin decimales: $2,999.</summary>
    public static string Format(decimal amount) => amount.ToString("C0", Culture);

    /// <summary>Importe con decimales, para desgloses financieros.</summary>
    public static string FormatExact(decimal amount) => amount.ToString("C2", Culture);
}
