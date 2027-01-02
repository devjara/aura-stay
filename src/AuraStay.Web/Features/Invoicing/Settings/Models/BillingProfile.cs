using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Lo que se puede enseñar del sello: de quién es, su número, cuándo vence y quién lo cargó.</summary>
public sealed record BillingSeal(string TaxId, string Serial, DateTime ExpiresAt, DateTime StoredAt)
{
    public string? StoredBy { get; init; }

    /// <summary>Está guardado y este equipo lo puede abrir. Solo lo trae Datos de facturación.</summary>
    public bool IsStored { get; init; }
}

/// <summary>Los datos fiscales del negocio, con las tasas que tiene hoy en Propiedad.</summary>
public sealed record BillingProfile(string Country, string TaxId, string Name, string Regime, string PostalCode, InvoiceRates Rates)
{
    /// <summary>El nombre con que los clientes conocen el negocio, no su razón social.</summary>
    public string PropertyName { get; init; } = "";

    /// <summary>El impuesto de hospedaje ya va dentro del precio, así que las reservas no lo guardan aparte.</summary>
    public bool LodgingTaxIncluded { get; init; }

    public SalesPlatforms Platforms { get; init; } = SalesPlatforms.None;
    public EventInvoicing Events { get; init; }
    public InvoicePeriod GlobalPeriod { get; init; } = InvoicePeriod.Month;
    public BillingSeal? Seal { get; init; }

    /// <summary>El sello es de este RFC y no ha vencido, aunque falten sus archivos.</summary>
    public bool IsSealCurrent => Seal is { } seal && seal.TaxId == TaxId && seal.ExpiresAt > DateTime.Now;

    /// <summary>Hay sello para firmar.</summary>
    public bool IsSealed => IsSealCurrent && Seal!.IsStored;

    /// <summary>Las reglas de <see cref="Country"/>. <c>null</c> mientras ahí no se pueda facturar.</summary>
    public ICountryInvoicing? Rules { get; init; }

    public InvoiceIssuer Issuer => new(TaxId, Name, Regime, PostalCode, Rates);

    /// <summary>El mismo negocio en otro país, con las reglas de ahí. Uno empezado cuenta como sin reglas.</summary>
    public BillingProfile In(string country, IInvoicingCountries countries) =>
        this with { Country = country, Rules = countries.Find(country) is { Invoices: not null } rules ? rules : null };

    public IReadOnlyList<InvoiceProblem> Problems => Rules?.Invoices?.CheckIssuer(Issuer) ?? [];

    /// <summary>Lo primero que falta en Impuestos. Solo lo trae Datos de facturación.</summary>
    public string? TaxProblem { get; init; }

    /// <summary>Ya se preparó alguna factura, aunque después se descartara.</summary>
    public bool HasInvoices { get; init; }

    public bool HasRules => IsReady && TaxProblem is null;

    public bool IsReady => Rules is not null && Problems.Count == 0;
}

/// <summary>El PDF propio que pidió el negocio y cuándo.</summary>
public sealed record InvoicePdfRequest(string Notes, DateTime RequestedAt);

/// <summary>Los datos que una empresa pide en sus facturas.</summary>
public sealed record Addenda(Guid Id, string TaxId, string Name, IReadOnlyList<InvoiceExtra> Fields);
