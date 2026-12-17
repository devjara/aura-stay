namespace AuraStay.Web.Common.Ui.Kpis;

/// <summary>
/// El tono de una tarjeta de indicador. Dice qué significa la cifra, no decora:
/// principal, información, bien, pendiente, problema o sin datos.
/// </summary>
public enum KpiTone
{
    Primary,
    Info,
    Success,
    Warning,
    Danger,
    Neutral,
    Purple,
    Orange
}

/// <summary>La variación contra el periodo anterior, ya redactada.</summary>
public sealed record KpiTrend(string Text, bool IsDown);

/// <summary>Un tramo de la barra repartida: su nombre, su cifra y su parte del total (0 a 100).</summary>
public sealed record KpiSegment(string Label, string Value, double Share, KpiTone Tone);

/// <summary>Una fila del detalle de la tarjeta.</summary>
public sealed record KpiDetail(string Label, string Value, KpiTone? Tone = null);

/// <summary>El enlace que lleva a resolver lo que la tarjeta señala.</summary>
public sealed record KpiAction(string Text, string Href);

/// <summary>Conversiones de los tonos heredados de las filas de indicadores.</summary>
public static class KpiTones
{
    /// <summary>
    /// Traduce las clases <c>bg-*</c> que usaban las filas de indicadores. Lo que no
    /// se reconoce cae en el tono principal.
    /// </summary>
    public static KpiTone FromLegacy(string? avatarClass) => avatarClass switch
    {
        null => KpiTone.Primary,
        var c when c.Contains("bg-success") => KpiTone.Success,
        var c when c.Contains("bg-info") => KpiTone.Info,
        var c when c.Contains("bg-warning") => KpiTone.Warning,
        var c when c.Contains("bg-danger") => KpiTone.Danger,
        var c when c.Contains("bg-secondary") => KpiTone.Purple,
        var c when c.Contains("bg-light") => KpiTone.Neutral,
        _ => KpiTone.Primary
    };

    /// <summary>El valor del atributo <c>data-tone</c> que lee el CSS.</summary>
    public static string Css(this KpiTone tone) => tone.ToString().ToLowerInvariant();
}
