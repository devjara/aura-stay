using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Lo que un país pide y ofrece al escribir los datos fiscales.</summary>
public interface ITaxCatalog
{
    /// <summary>Cuántos caracteres tiene el código postal. Con cero no se pide.</summary>
    int PostalCodeLength { get; }

    /// <summary>Los regímenes que se ofrecen. Vacío si el país no lo pide.</summary>
    IReadOnlyList<InvoiceOption> RegimesFor(PartyKind? kind);

    /// <summary>Los usos que admite un régimen, con el más común primero. Vacío si el país no lo pide.</summary>
    IReadOnlyList<InvoiceOption> UsesFor(string? regime);
}
