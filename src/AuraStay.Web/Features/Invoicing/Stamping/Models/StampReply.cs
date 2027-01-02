namespace AuraStay.Web.Features.Invoicing.Stamping.Models;

/// <summary>Qué pasó con un envío. Solo <c>Unavailable</c> se puede repetir sin cambiar nada.</summary>
public enum StampOutcome { Stamped, Rejected, Unavailable, NotAuthorized }

/// <summary>La respuesta del proveedor: el timbre tal como llegó, o el motivo.</summary>
public sealed record StampReply(StampOutcome Outcome, string? Stamp = null, string? Code = null, string? Message = null, string? Detail = null);

/// <summary>Los timbres de la cuenta.</summary>
public sealed record StampBalance(int Available, int Used, bool IsUnlimited);
