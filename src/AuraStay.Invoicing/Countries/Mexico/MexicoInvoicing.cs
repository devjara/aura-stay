using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>México, armado con sus piezas: un solo CFDI 4.0 con el hospedaje y el restaurante.</summary>
public sealed class MexicoInvoicing : ICountryInvoicing
{
    internal const string Iso = "MX";

    public string Country => Iso;
    public string Currency => "MXN";
    public ITaxIdRules TaxIds { get; } = new MexicoTaxIds();
    public ITaxCatalog Catalog { get; } = new MexicoCatalog();
    public ITaxRateRules? Rates { get; } = new MexicoRates();
    public IInvoiceRules? Invoices { get; } = new MexicoInvoices();
    public ISealRules? Seal { get; } = new SealReader();
    public IStampRules? Stamp { get; } = new MexicoStamp();
    public ICancelRules? Cancel { get; } = new MexicoCancel(new MexicoInvoices());
    public IGlobalInvoiceRules? Global { get; } = new PublicInvoice();
    public IInvoiceFileRules? File { get; } = new MexicoFile();
    public IInvoicePrintRules? Print { get; } = new MexicoPrint();

    /// <summary>La global va a quien vive en México y no da sus datos.</summary>
    private sealed class PublicInvoice : IGlobalInvoiceRules
    {
        public InvoiceCustomer Customer { get; } = new() { Residence = Iso, Name = MexicoRecipient.PublicName, IsGeneralPublic = true };
    }
}
