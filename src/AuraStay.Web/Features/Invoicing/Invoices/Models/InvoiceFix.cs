namespace AuraStay.Web.Features.Invoicing.Invoices.Models;

/// <summary>Los datos del cliente que se corrigen en la misma tarjeta del rechazo.</summary>
public sealed record InvoiceFix(string Name, string PostalCode, string Regime, string Use);
