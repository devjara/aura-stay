using System.Globalization;

namespace AuraStay.Web.Features.Dashboard.Models;

/// <summary>
/// Los textos que repiten varias tarjetas del panel: porcentajes, plurales e iniciales.
/// </summary>
public static class DashboardText
{
    public static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    public static string Percent(double value) => $"{value.ToString("0.#", Spanish)}%";

    public static string Percent(decimal value) => $"{value.ToString("0.#", Spanish)}%";

    /// <summary>El porcentaje con su signo delante: «+12%», «-3,5%».</summary>
    public static string Signed(double value) => (value > 0 ? "+" : "") + Percent(value);

    /// <summary>«1 llegada», «3 llegadas».</summary>
    public static string Count(int value, string singular, string plural) =>
        $"{value} {(value == 1 ? singular : plural)}";

    public static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
        };
    }

    /// <summary>«Viernes 25 de diciembre»: solo la primera letra en mayúscula.</summary>
    public static string LongDay(DateOnly date)
    {
        var text = date.ToString("dddd d 'de' MMMM", Spanish);
        return char.ToUpper(text[0], Spanish) + text[1..];
    }

    public static string Day(DateOnly date) => date.ToString("ddd d MMM", Spanish);

    /// <summary>De «mié 9» hace «Mié 9», la etiqueta bajo cada barra.</summary>
    public static string DayShort(string label)
    {
        var space = label.IndexOf(' ');
        return space <= 0 ? label : char.ToUpper(label[0], Spanish) + label[1..];
    }
}
