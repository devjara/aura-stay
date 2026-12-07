namespace AuraStay.Web.Features.Hospitality.RateRules.Models;

/// <summary>
/// Las cuatro cifras de la cabecera de Reglas de tarifa.
/// </summary>
public sealed record RateRuleKpis(
    /// <summary>Reglas encendidas, vigentes o no.</summary>
    int ActiveRules,

    /// <summary>Encendidas que fijan precio esta noche (vigencia y día).</summary>
    int CurrentToday,

    /// <summary>La siguiente regla futura más cercana, si hay alguna.</summary>
    RateRule? NextSeason,

    /// <summary>Unidades con al menos una regla encendida.</summary>
    int CoveredUnits,

    /// <summary>Unidades del inventario, para leer la cobertura como fracción.</summary>
    int TotalUnits,

    /// <summary>
    /// Unidades que hoy solo dependen de su tarifa base.
    /// </summary>
    IReadOnlyList<string> UncoveredUnits)
{
    public static readonly RateRuleKpis Empty = new(0, 0, null, 0, 0, []);

    public bool FullyCovered => TotalUnits > 0 && CoveredUnits == TotalUnits;

    /// <summary>
    /// Igualdad escrita a mano por <see cref="UncoveredUnits"/>.
    /// </summary>
    public bool Equals(RateRuleKpis? other) =>
        other is not null
        && ActiveRules == other.ActiveRules
        && CurrentToday == other.CurrentToday
        && NextSeason == other.NextSeason
        && CoveredUnits == other.CoveredUnits
        && TotalUnits == other.TotalUnits
        && UncoveredUnits.SequenceEqual(other.UncoveredUnits, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();

        hash.Add(ActiveRules);
        hash.Add(CurrentToday);
        hash.Add(NextSeason);
        hash.Add(CoveredUnits);
        hash.Add(TotalUnits);

        foreach (var unit in UncoveredUnits)
            hash.Add(unit, StringComparer.Ordinal);

        return hash.ToHashCode();
    }
}
