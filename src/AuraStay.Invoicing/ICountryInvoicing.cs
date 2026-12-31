namespace AuraStay.Invoicing;

/// <summary>Las reglas de facturación de un país.</summary>
public interface ICountryInvoicing
{
    /// <summary>ISO-2 del país, ej. <c>MX</c>.</summary>
    string Country { get; }

    string Currency { get; }

    /// <summary>Cómo se llama ahí el identificador fiscal, ej. <c>RFC</c>.</summary>
    string TaxIdName { get; }

    /// <summary>Cuántos caracteres tiene el código postal. Con cero no se pide.</summary>
    int PostalCodeLength { get; }

    /// <summary>Si el negocio firma con un sello propio que se puede comprobar.</summary>
    bool HasSeal { get; }

    /// <summary>Si las ventas sin cliente se juntan en una sola factura.</summary>
    bool HasGlobalInvoice { get; }

    /// <summary>Si las empresas pueden pedir datos suyos en la factura, ej. la adenda de México.</summary>
    bool HasAddenda { get; }

    TaxIdCheck CheckTaxId(string? taxId);

    /// <summary>Si es el identificador que se pone cuando el cliente no da el suyo.</summary>
    bool IsGeneric(string? taxId);

    /// <summary>Persona o empresa según el identificador; nada mientras no esté completo.</summary>
    PartyKind? KindOf(string? taxId);

    /// <summary>Los regímenes que se ofrecen. Vacío si el país no lo pide.</summary>
    IReadOnlyList<InvoiceOption> RegimesFor(PartyKind? kind);

    /// <summary>Los usos que admite un régimen, con el más común primero. Vacío si el país no lo pide.</summary>
    IReadOnlyList<InvoiceOption> UsesFor(string? regime);

    /// <summary>Lo que le falta al negocio para poder facturar.</summary>
    IReadOnlyList<InvoiceProblem> CheckIssuer(InvoiceIssuer issuer);

    /// <summary>Los documentos que salen de una cuenta, uno o varios, o lo que falta para emitirlos.</summary>
    InvoicePlan Plan(InvoiceRequest request);

    /// <summary>La nota de crédito por una parte de una factura, con sus impuestos en proporción.</summary>
    InvoiceDocument CreditNote(InvoiceDocument original, decimal amount, string description);

    /// <summary>La clave oficial de un motivo de cancelación.</summary>
    string CancelCode(CancelReason reason);

    /// <summary>Comprueba el sello del negocio. No guarda los archivos ni la contraseña.</summary>
    SealCheck CheckSeal(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc);
}

/// <summary>Los países que AuraStay sabe facturar.</summary>
public static class InvoicingCountries
{
    public static readonly IReadOnlyList<ICountryInvoicing> All = [new Mexico.MexicoInvoicing()];

    /// <summary><c>null</c> si ese país todavía no está hecho.</summary>
    public static ICountryInvoicing? Find(string? country) =>
        All.FirstOrDefault(c => string.Equals(c.Country, country, StringComparison.OrdinalIgnoreCase));
}
