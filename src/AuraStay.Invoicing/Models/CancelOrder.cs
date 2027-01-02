namespace AuraStay.Invoicing.Models;

/// <summary>Lo que se pide cancelar. La que la sustituye solo va con <see cref="CancelReason.Replaced"/>.</summary>
public sealed record CancelOrder(string IssuerTaxId, string FiscalId, CancelReason Reason, DateTime On, string? ReplacementId = null);
