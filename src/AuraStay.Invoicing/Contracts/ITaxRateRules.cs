using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Las tasas que la ley de un país deja elegir al negocio.</summary>
public interface ITaxRateRules
{
    /// <summary>Las tasas de IVA del país, con las que no se pueden usar en ese código postal apagadas.</summary>
    IReadOnlyList<VatRate> VatFor(string? postalCode, DateOnly today);

    /// <summary>El estado de un código postal. <c>null</c> si no se sabe.</summary>
    string? StateOf(string? postalCode);
}
