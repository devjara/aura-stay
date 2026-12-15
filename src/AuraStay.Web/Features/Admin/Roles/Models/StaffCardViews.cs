namespace AuraStay.Web.Features.Admin.Roles.Models;

/// <summary>
/// La ficha de acceso de una persona: lo que puede hacer en AuraStay y lo que movió de dinero. No es un expediente.
/// </summary>
public sealed record StaffCard(
    StaffCardPerson Person,
    bool IsSelf,
    bool CanGrant,
    bool CanEditAccount,
    bool CanSetFloat,
    bool AllAccess,
    string RoleName,
    string RoleColor,
    IReadOnlyList<StaffCardModule> Modules,
    IReadOnlyList<AccessExceptionRow> Exceptions,
    StaffCardMoney Money,
    StaffCardCash Cash,
    IReadOnlyList<StaffCardActivity> Today)
{
    public int ActiveExceptions => Exceptions.Count(x => x.ExpiresAtUtc is null || x.ExpiresAtUtc > DateTime.UtcNow);
}

/// <summary>Lo justo para reconocer a la persona y su cuenta de acceso.</summary>
public sealed record StaffCardPerson(Guid Id, string Name, string Email, Guid RoleId, bool AccessEnabled,
    bool InvitationPending, bool HasPin, DateTime? LastAccessAtUtc)
{
    /// <summary>El PIN se bloqueó por intentos fallidos y espera a que alguien lo desbloquee.</summary>
    public bool PinLocked { get; init; }

    public string Initials => AccessCatalog.Initials(Name);
    public string LastAccessLabel => InvitationPending ? "Sin ingresar" : AccessCatalog.LastAccess(LastAccessAtUtc);
    public string StatusLabel => !AccessEnabled ? "Suspendido" : InvitationPending ? "Invitación pendiente" : "Activo";
    public string StatusColor => !AccessEnabled ? "danger" : InvitationPending ? "warning" : "success";
}

/// <summary>Un módulo: lo que dice su perfil y cómo queda con su excepción encima.</summary>
public sealed record StaffCardModule(string Key, string Name, string Group, string ProfileLevel, string EffectiveLevel,
    bool EffectiveView, bool FromException);

/// <summary>Los cuatro números de dinero de la ficha.</summary>
public sealed record StaffCardMoney(decimal CollectedToday, int ChargesToday, decimal CashToday, bool BoxOpen,
    DateTimeOffset? BoxOpenedAt, decimal MonthDifference, int MonthFlags, int RefundsRequested,
    IReadOnlyList<string> RefundApprovers);

/// <summary>Su caja: el fondo que recibe, si tiene PIN y sus últimos cortes.</summary>
public sealed record StaffCardCash(decimal? OwnFloat, decimal DefaultFloat, IReadOnlyList<StaffCardCut> LastCuts)
{
    public decimal Float => OwnFloat ?? DefaultFloat;
}

/// <summary>Un corte suyo con su bandera y la nota de quien la revisó.</summary>
public sealed record StaffCardCut(Guid Id, string Code, bool IsFinal, DateTimeOffset At, decimal Difference,
    bool IsFlagged, string? ReviewedByName, string? ReviewNote);

/// <summary>Un movimiento que registró hoy en el sistema.</summary>
public sealed record StaffCardActivity(DateTimeOffset At, string Text, decimal? Amount, string Tone);
