using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El RFC visto por las pantallas, que lo reciben a medio escribir.</summary>
internal sealed class MexicoTaxIds : ITaxIdRules
{
    public string Name => "RFC";

    public FieldTyping Typing { get; } = new("[A-ZÑ&0-9]", Rfc.Prefix, Rfc.PersonLength);

    public TaxIdCheck Check(string? taxId) => Rfc.Parse(taxId) switch
    {
        null => TaxIdCheck.Invalid,
        { HasMatchingDigit: false } => TaxIdCheck.Doubtful,
        _ => TaxIdCheck.Valid
    };

    public bool IsGeneric(string? taxId) => Rfc.Parse(taxId) is { IsGeneric: true };

    public PartyKind? KindOf(string? taxId) => Rfc.Clean(taxId).Length switch
    {
        Rfc.CompanyLength => PartyKind.Company,
        Rfc.PersonLength => PartyKind.Person,
        _ => null
    };
}
