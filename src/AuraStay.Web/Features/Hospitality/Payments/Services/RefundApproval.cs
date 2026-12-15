using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>Quien puede autorizar un reembolso: nombre para la lista del modal.</summary>
public sealed record RefundApprover(Guid Id, string Name);

/// <summary>
/// Las reglas del reembolso con dos PIN: lo pide quien atiende con el suyo y lo autoriza otra persona con el permiso crítico de Pagos y el suyo.
/// </summary>
public static class RefundApproval
{
    public const string NoApproverMessage = "Elige quién autoriza el reembolso.";
    public const string SelfApprovalMessage = "Quien autoriza tiene que ser otra persona.";
    public const string ApproverCannotMessage = "Esa persona no puede autorizar reembolsos: le falta el permiso crítico de Pagos.";
    public const string NoOwnPinMessage = "No tienes PIN de mostrador. Pide que te lo asignen en Usuarios y roles.";
    public const string WrongOwnPinMessage = "Tu PIN no coincide.";
    public const string WrongApproverPinMessage = "El PIN de quien autoriza no coincide.";

    /// <summary>
    /// Por qué no vale la autorización; <c>null</c> si vale. Los PIN se comprueban después, con <see cref="PinFailure"/>.
    /// </summary>
    public static string? Denied(Guid requesterId, Guid? approverId, UserGrants? approverGrants)
    {
        if (approverId is not { } approver || approver == Guid.Empty)
            return NoApproverMessage;

        if (approver == requesterId)
            return SelfApprovalMessage;

        return approverGrants is { } grants && grants.Allows(ModuleAccess.Payments, AccessLevel.Critical)
            ? null
            : ApproverCannotMessage;
    }

    /// <summary>
    /// Qué PIN falló; <c>null</c> si los dos coinciden. Primero el de quien pide: es quien está frente a la pantalla.
    /// </summary>
    public static string? PinFailure(bool requesterHasPin, bool requesterPinOk, bool approverPinOk) =>
        !requesterHasPin ? NoOwnPinMessage
        : !requesterPinOk ? WrongOwnPinMessage
        : !approverPinOk ? WrongApproverPinMessage
        : null;
}
