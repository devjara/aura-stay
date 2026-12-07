using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Veredicto de un traslape: quién fija el precio en las noches compartidas.
/// </summary>
public enum OverlapVerdict
{
    /// <summary>La regla que se está editando manda.</summary>
    ThisWins = 0,

    /// <summary>Manda la otra: la que se edita no se notará en esas noches.</summary>
    OtherWins = 1
}

/// <summary>Un traslape concreto, ya resuelto.</summary>
public sealed record RuleOverlap(RateRule Other, OverlapVerdict Verdict, int SharedNights);
