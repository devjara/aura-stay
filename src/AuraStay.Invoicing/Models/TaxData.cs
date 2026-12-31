namespace AuraStay.Invoicing.Models;

public enum PartyKind { Person, Company }

/// <summary>Si un identificador fiscal está bien escrito.</summary>
public enum TaxIdCheck
{
    Invalid,

    /// <summary>La forma es correcta y el dígito verificador no cuadra: se confirma con el cliente.</summary>
    Doubtful,

    Valid
}

/// <summary>Una opción de un catálogo fiscal.</summary>
public sealed record InvoiceOption(string Code, string Name)
{
    public string Label => $"{Code} · {Name}";
}

/// <summary>Las tasas del negocio, en por ciento.</summary>
public sealed record InvoiceRates(decimal Vat, decimal LodgingTax);
