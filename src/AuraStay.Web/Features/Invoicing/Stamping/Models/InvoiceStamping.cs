using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Stamping.Models;

/// <summary>El sello con el que firma un negocio. Solo pasa por memoria.</summary>
public sealed record BusinessSeal(byte[] Certificate, byte[] PrivateKey, string Password);

/// <summary>En qué va el timbre de una factura.</summary>
public sealed record StampView(StampState State, DateTime SentAt)
{
    public Guid? SentById { get; init; }
    public string? FiscalId { get; init; }
    public DateTime? StampedAt { get; init; }

    /// <summary>El motivo del proveedor, tal como lo dijo.</summary>
    public string? Reason { get; init; }

    public string? Detail { get; init; }

    /// <summary>El dato del cliente que señala el rechazo.</summary>
    public InvoiceField? Field { get; init; }

    public DateTime? NextAttemptAt { get; init; }

    /// <summary>Se hizo en el ambiente de pruebas: no tiene validez fiscal.</summary>
    public bool IsTest { get; init; }
}
