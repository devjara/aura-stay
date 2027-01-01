using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>El envío a timbrar de una factura. Sin fila, todavía no se ha mandado.</summary>
public class InvoiceStamp
{
    public Guid InvoiceId { get; set; }
    public Guid PropertyId { get; set; }
    public StampState State { get; set; }

    /// <summary>La clave con que se repite un envío sin timbrar dos veces. Cambia al volver a firmar.</summary>
    public Guid SendKey { get; set; }

    /// <summary>El archivo firmado. Un reintento manda este mismo.</summary>
    public string SignedFile { get; set; } = "";

    /// <summary>La fecha que lleva el archivo, en la hora del negocio.</summary>
    public DateTime IssuedAt { get; set; }

    public bool IsTest { get; set; }
    public int Attempts { get; set; }
    public DateTime RequestedAtUtc { get; set; }
    public Guid? RequestedByUserId { get; set; }

    /// <summary>Cuándo toca volver a mandarla. <c>null</c> si ya hay respuesta.</summary>
    public DateTime? NextAttemptAtUtc { get; set; }

    public string? StampedFile { get; set; }

    /// <summary>El folio fiscal.</summary>
    public string? FiscalId { get; set; }

    /// <summary>La hora que puso quien la timbró.</summary>
    public DateTime? StampedAt { get; set; }

    /// <summary>Lo que contestó el proveedor si no la timbró.</summary>
    public string? Reason { get; set; }

    public string? Detail { get; set; }

    public Invoice? Invoice { get; set; }
}
