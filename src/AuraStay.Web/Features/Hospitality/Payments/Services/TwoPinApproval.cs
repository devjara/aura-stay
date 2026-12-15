using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>Quien puede autorizar un movimiento de dinero: nombre para la lista del modal.</summary>
public sealed record CashApprover(Guid Id, string Name);

/// <summary>Lo que teclean en el modal para autorizar con dos PIN. Los PIN no se guardan.</summary>
public sealed record CashApproval(Guid? ApproverId, string RequesterPin, string ApproverPin);

/// <summary>
/// Las reglas de la autorización con dos PIN: lo pide quien atiende con el suyo y lo autoriza otra persona con el permiso crítico de Pagos y el suyo. La usan el reembolso, la salida de efectivo por encima del tope y el cobro con fecha de otro día.
/// </summary>
public static class TwoPinApproval
{
    public const int MaxFailures = 5;

    public const string NoApproverMessage = "Elige quién autoriza.";
    public const string SelfApprovalMessage = "Quien autoriza tiene que ser otra persona.";
    public const string ApproverCannotMessage = "Esa persona no puede autorizar: le falta el permiso crítico de Pagos o su PIN.";
    public const string NoOwnPinMessage = "No tienes PIN de mostrador. Pide que te lo asignen en Usuarios y roles.";
    public const string WrongOwnPinMessage = "Tu PIN no coincide.";
    public const string WrongApproverPinMessage = "El PIN de quien autoriza no coincide.";
    public const string OwnLockedMessage = "Tu PIN está bloqueado por intentos fallidos. Pide que te lo desbloqueen en Usuarios y roles.";
    public const string ApproverLockedMessage = "El PIN de quien autoriza está bloqueado por intentos fallidos. Elige a otra persona o pide que se lo desbloqueen.";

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

    /// <summary>Si con estos fallos seguidos el PIN queda bloqueado.</summary>
    public static bool Locks(int failures) => failures >= MaxFailures;

    /// <summary>El aviso que acompaña a un PIN equivocado: cuántos intentos quedan o que ya se bloqueó.</summary>
    public static string AfterFailure(string message, int failures, bool own)
    {
        var left = MaxFailures - failures;

        if (left <= 0)
            return own ? OwnLockedMessage : ApproverLockedMessage;

        return left == 1
            ? $"{message} Queda un intento antes de bloquearlo."
            : $"{message} Quedan {left} intentos antes de bloquearlo.";
    }
}
