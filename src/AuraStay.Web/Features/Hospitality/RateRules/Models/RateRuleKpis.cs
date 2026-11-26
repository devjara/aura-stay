namespace AuraStay.Web.Features.Hospitality.RateRules.Models;

/// <summary>
/// Las cuatro cifras de la cabecera de Reglas de tarifa.
/// </summary>
/// <remarks>
/// Se calculan sobre <b>todas</b> las reglas, no sobre las filtradas: un KPI
/// que cambia al tocar un filtro no sirve para decidir nada.
/// </remarks>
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
    /// <remarks>
    /// Es el aviso sutil que pide el diseño. No es un error —una unidad puede
    /// vivir de su base a propósito—, pero sí lo primero que alguien quiere
    /// saber cuando una temporada no se está cobrando.
    /// </remarks>
    IReadOnlyList<string> UncoveredUnits)
{
    public static readonly RateRuleKpis Empty = new(0, 0, null, 0, 0, []);

    public bool FullyCovered => TotalUnits > 0 && CoveredUnits == TotalUnits;

    /// <summary>
    /// Igualdad escrita a mano por <see cref="UncoveredUnits"/>.
    /// </summary>
    /// <remarks>
    /// La que genera el compilador compara cada miembro con su comparador por
    /// defecto, y para una lista eso es <b>igualdad de referencia</b>: dos
    /// cálculos del mismo estado saldrían distintos solo por haber construido
    /// dos listas. Un record que promete semántica de valor y no la cumple es
    /// peor que una clase que no la promete: aquí engañaría al cambio de
    /// parámetros de Blazor, que redibujaría la tira de KPIs en cada recarga,
    /// y a cualquiera que compare dos lecturas para ver si algo se movió.
    /// </remarks>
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
