namespace AuraStay.Invoicing.Contracts;

/// <summary>Los países que AuraStay conoce, terminados o empezados.</summary>
public interface IInvoicingCountries
{
    IReadOnlyList<ICountryInvoicing> All { get; }

    /// <summary>El de un negocio que todavía no ha elegido.</summary>
    ICountryInvoicing Default { get; }

    /// <summary><c>null</c> si ese país no está.</summary>
    ICountryInvoicing? Find(string? country);
}
