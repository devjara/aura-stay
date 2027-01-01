namespace AuraStay.Invoicing.Models;

/// <summary>Lo que una factura timbrada enseña impreso: el folio, los sellos y dónde se comprueba.</summary>
public sealed record StampFacts(string FiscalId, DateTime IssuedAt, DateTime StampedAt, string IssuerSerial, string StampSerial, string IssuerSeal, string StampSeal, string Original, string CheckUrl);
