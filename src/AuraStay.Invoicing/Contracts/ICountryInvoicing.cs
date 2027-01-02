namespace AuraStay.Invoicing.Contracts;

/// <summary>Un país, armado con sus piezas. La que ahí no existe es <c>null</c>.</summary>
public interface ICountryInvoicing
{
    /// <summary>ISO-2 del país, ej. <c>MX</c>.</summary>
    string Country { get; }

    string Currency { get; }

    ITaxIdRules TaxIds { get; }

    ITaxCatalog Catalog { get; }

    /// <summary>Las tasas que marca la ley. <c>null</c> donde todavía se escriben a mano.</summary>
    ITaxRateRules? Rates { get; }

    /// <summary>Cómo se arman sus documentos. <c>null</c> en un país empezado, que todavía no factura.</summary>
    IInvoiceRules? Invoices { get; }

    /// <summary>El sello propio con el que firma el negocio, si se puede comprobar.</summary>
    ISealRules? Seal { get; }

    /// <summary>Lo que pone el proveedor al timbrar. <c>null</c> si el país no timbra.</summary>
    IStampRules? Stamp => null;

    /// <summary>Cómo se pide cancelar una ya timbrada. <c>null</c> si el país no timbra.</summary>
    ICancelRules? Cancel => null;

    /// <summary>La factura que junta las ventas sin cliente.</summary>
    IGlobalInvoiceRules? Global { get; }

    /// <summary>El archivo oficial, para enseñarlo antes de emitir. <c>null</c> si todavía no se sabe armar.</summary>
    IInvoiceFileRules? File { get; }

    /// <summary>Lo que va en la hoja impresa. <c>null</c> si el país todavía no lo pide.</summary>
    IInvoicePrintRules? Print { get; }
}
