using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>Una solicitud para cancelar una factura timbrada. Cada intento es una fila.</summary>
public class InvoiceCancellation
{
    public Guid Id { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>La factura que ocupa su lugar, si se corrigió un dato o se separó una venta.</summary>
    public Guid? ReplacementInvoiceId { get; set; }

    public CancelReason Reason { get; set; }
    public CancelState State { get; set; }

    /// <summary>La solicitud firmada. Un reintento manda esta misma.</summary>
    public string? SignedFile { get; set; }

    public int Attempts { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public Guid? RequestedByUserId { get; set; }

    /// <summary>Cuándo toca volver a mandarla o a preguntar. <c>null</c> si ya terminó.</summary>
    public DateTime? NextAttemptAtUtc { get; set; }

    /// <summary>Cuándo la recibió el SAT. Todavía no significa que esté cancelada.</summary>
    public DateTime? ReceivedAtUtc { get; set; }

    /// <summary>El acuse, tal como llegó.</summary>
    public string? Receipt { get; set; }

    public DateTime? AnsweredAtUtc { get; set; }

    /// <summary>El cliente no contestó a tiempo y la factura sigue vigente.</summary>
    public bool IsExpired { get; set; }

    /// <summary>Lo que contestó el proveedor si no la recibió.</summary>
    public string? Problem { get; set; }

    public DateTime? KeptAtUtc { get; set; }
    public Guid? KeptByUserId { get; set; }

    public Invoice? Invoice { get; set; }
}
