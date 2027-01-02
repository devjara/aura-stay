using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;

namespace AuraStay.Web.Features.Invoicing.Invoices.Models;

/// <summary>A quién se le factura, para dibujarlo.</summary>
public enum CustomerKind { Person, Company, Public }

/// <summary>Cómo se presenta un cliente en Facturas: quién es y de qué país son sus datos fiscales.</summary>
public static class CustomerLook
{
    /// <summary>El público en general se reconoce por el nombre que le da el país.</summary>
    public static CustomerKind Of(PartyKind kind, string? name, string? publicName) =>
        publicName is not null && string.Equals(name, publicName, StringComparison.OrdinalIgnoreCase) ? CustomerKind.Public
        : kind == PartyKind.Company ? CustomerKind.Company : CustomerKind.Person;

    /// <summary>Las de las dos primeras palabras que empiezan con letra.</summary>
    public static string Initials(string? name) =>
        string.Concat((name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetter(w[0])).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    /// <summary>Lo que va bajo el nombre. Sin país, todavía no se tienen sus datos fiscales.</summary>
    public static string Describe(CustomerKind kind, string? country, string? taxId) => country is null ? InvoicingTexts.Get("UiNoTaxData")
        : string.Join(" · ", new[] { kind switch { CustomerKind.Company => InvoicingTexts.Get("UiCompany"), CustomerKind.Person => InvoicingTexts.Get("UiPerson"), _ => "" }, HotelCountries.NameOf(country), taxId }.Where(t => !string.IsNullOrEmpty(t)));
}
