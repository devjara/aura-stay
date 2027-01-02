using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Stamping.Models;

/// <summary>Qué pasó al pedir una cancelación. <c>Received</c> no asegura que se cancele.</summary>
public enum CancelOutcome { Received, Rejected, Unavailable }

/// <summary>La respuesta del proveedor: el acuse, o el motivo.</summary>
public sealed record CancelReply(CancelOutcome Outcome, string? Receipt = null, string? Message = null);

/// <summary>Si una factura se puede cancelar y si el cliente tiene que aceptar.</summary>
public enum CancelPath { Unknown, NotAllowed, AtOnce, NeedsCustomer }

/// <summary>En qué va la solicitud según el SAT.</summary>
public enum CancelProgress { None, InProcess, Refused, Expired }

/// <summary>Lo que dice el SAT de una factura timbrada.</summary>
public sealed record FiscalStatus(bool IsFound, bool IsCancelled, CancelPath Path, CancelProgress Progress);

/// <summary>En qué va una solicitud de cancelación.</summary>
public sealed record CancelView(Guid Id, CancelState State, CancelReason Reason, DateTime RequestedAt)
{
    public Guid? RequestedById { get; init; }
    public Guid? ReplacementId { get; init; }
    public DateTime? AnsweredAt { get; init; }

    /// <summary>El último día del cliente para contestar.</summary>
    public DateOnly? AnswerBy { get; init; }

    public bool IsExpired { get; init; }
    public bool HasReceipt { get; init; }
    public string? Problem { get; init; }
    public DateTime? KeptAt { get; init; }
    public Guid? KeptById { get; init; }

    /// <summary>En camino o esperando respuesta.</summary>
    public bool IsMoving => State is CancelState.Held or CancelState.Sending or CancelState.Asking;

    /// <summary>No se logró y falta decidir qué hacer.</summary>
    public bool NeedsDecision => State is CancelState.Refused or CancelState.Failed;
}
