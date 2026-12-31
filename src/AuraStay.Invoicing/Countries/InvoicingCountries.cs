using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Countries.Mexico;

namespace AuraStay.Invoicing.Countries;

/// <summary>La lista de países. El primero es el de quien todavía no ha elegido.</summary>
public sealed class InvoicingCountries(ICountryInvoicing first, params IReadOnlyList<ICountryInvoicing> others) : IInvoicingCountries
{
    /// <summary>Los que trae AuraStay.</summary>
    public static readonly InvoicingCountries BuiltIn = new(new MexicoInvoicing());

    public IReadOnlyList<ICountryInvoicing> All { get; } = [first, .. others];

    public ICountryInvoicing Default => first;

    public ICountryInvoicing? Find(string? country) =>
        All.FirstOrDefault(c => string.Equals(c.Country, country, StringComparison.OrdinalIgnoreCase));
}
