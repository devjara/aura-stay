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
/// <remarks>
/// Trae el veredicto hecho y no solo las dos reglas: el aviso del formulario
/// y el precio que cobrará el motor tienen que salir de la misma comparación,
/// o el aviso acabará prometiendo algo que no pasa.
/// </remarks>
public sealed record RuleOverlap(RateRule Other, OverlapVerdict Verdict, int SharedNights);
