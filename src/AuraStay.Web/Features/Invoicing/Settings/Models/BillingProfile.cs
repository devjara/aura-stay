using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>El sello comprobado. AuraStay no tiene los archivos.</summary>
public sealed record BillingSeal(string TaxId, string Serial, DateTime ExpiresAt, DateTime CheckedAt);

/// <summary>Los datos fiscales del negocio, con las tasas que tiene hoy en Propiedad.</summary>
public sealed record BillingProfile(string Country, string TaxId, string Name, string Regime, string PostalCode, InvoiceRates Rates)
{
    /// <summary>El impuesto de hospedaje ya va dentro del precio, así que las reservas no lo guardan aparte.</summary>
    public bool LodgingTaxIncluded { get; init; }

    public EventInvoicing Events { get; init; }
    public InvoicePeriod GlobalPeriod { get; init; } = InvoicePeriod.Month;
    public BillingSeal? Seal { get; init; }

    /// <summary>El sello es de este RFC y no ha vencido.</summary>
    public bool IsSealed => Seal is { } seal && seal.TaxId == TaxId && seal.ExpiresAt > DateTime.Now;

    public ICountryInvoicing? Rules => InvoicingCountries.Find(Country);

    public InvoiceIssuer Issuer => new(TaxId, Name, Regime, PostalCode, Rates);

    public IReadOnlyList<InvoiceProblem> Problems => Rules?.CheckIssuer(Issuer) ?? [];

    public bool IsReady => Rules is not null && Problems.Count == 0;
}

/// <summary>Los datos que una empresa pide en sus facturas.</summary>
public sealed record Addenda(Guid Id, string TaxId, string Name, IReadOnlyList<InvoiceExtra> Fields);
