using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Wristbands.Services;

/// <summary>Las reglas de las pulseras sin base de datos: cómo se lee una y cuándo se puede poner.</summary>
public static class WristbandRules
{
    /// <summary>
    /// Deja solo letras y números en mayúsculas. El lector USB puede teclear
    /// el UID con o sin dos puntos, y el código visible puede venir en minúsculas.
    /// </summary>
    public static string Key(string? text) =>
        string.Concat((text ?? "").Where(char.IsLetterOrDigit)).ToUpperInvariant();

    /// <summary>Una lectura coincide con el UID del chip o con el código impreso.</summary>
    public static bool Matches(string read, string code, string? uid)
    {
        var key = Key(read);
        return key.Length > 0 && (key == Key(code) || (uid is not null && key == Key(uid)));
    }

    /// <summary>Solo se ponen pulseras a quien ya va a llegar o ya está en casa.</summary>
    public static bool AcceptsWristbands(BookingStatus status) =>
        status is BookingStatus.Confirmed or BookingStatus.CheckedIn;

    public static string Condition(TagCondition condition) => condition switch
    {
        TagCondition.Damaged => "dañada",
        TagCondition.Lost => "extraviada",
        TagCondition.Retired => "dada de baja",
        _ => "en buen estado"
    };
}
