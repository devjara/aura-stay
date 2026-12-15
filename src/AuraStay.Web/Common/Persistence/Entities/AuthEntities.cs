using AuraStay.Web.Common.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Common.Persistence.Entities;


/// <summary>Usuario del panel.</summary>
public class User : IdentityUser<Guid>
{
    /// <summary><c>null</c> solo para <see cref="UserRole.SuperAdmin"/>.</summary>
    public Guid? PropertyId { get; set; }

    /// <summary>Nombre para mostrar: «Gerencia», «Recepción».</summary>
    public string FullName { get; set; } = "";

    /// <summary>
    /// Rol, como columna y no como tabla de Identity.
    /// </summary>
    public UserRole Role { get; set; }

    /// <summary>
    /// Si no, no entra.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// El área de su puesto para las metas: decide qué plantilla le toca.
    /// </summary>
    public AuraStay.Web.Features.Hospitality.Reporting.Models.TeamArea? TeamArea { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// El perfil de acceso: qué módulos ve, edita y en cuáles hace acciones críticas.
    /// </summary>
    public Guid? AccessRoleId { get; set; }

    /// <summary>
    /// El PIN de mostrador, cifrado como una contraseña. Nunca en claro.
    /// </summary>
    public string? PinHash { get; set; }

    /// <summary>Intentos fallidos seguidos del PIN. Vuelve a cero con un acierto, un desbloqueo o un PIN nuevo.</summary>
    public int FailedPinAttempts { get; set; }

    /// <summary>Desde cuándo está bloqueado el PIN. <c>null</c> = no lo está.</summary>
    public DateTime? PinLockedAtUtc { get; set; }

    /// <summary>El fondo que recibe al abrir su cajita. <c>null</c> = el fondo por defecto del hotel.</summary>
    public decimal? CashFloat { get; set; }

    /// <summary>Cuándo se dio de alta con contraseña temporal. <c>null</c> en las cuentas sembradas.</summary>
    public DateTime? InvitedAtUtc { get; set; }

    public AccessRole? AccessRole { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}

/// <summary>Un perfil de acceso de la propiedad: «Recepción», «Bell Desk / Equipaje».</summary>
public class AccessRole
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>Clave de color del tema: <c>primary</c>, <c>info</c>, <c>purple</c>…</summary>
    public string Color { get; set; } = "primary";

    /// <summary>
    /// «Administrador»: acceso total, no se edita ni se borra.
    /// </summary>
    public bool IsSystem { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<AccessRoleGrant> Grants { get; set; } = [];
}

/// <summary>Una fila de la matriz: qué puede hacer un perfil en un módulo.</summary>
public class AccessRoleGrant
{
    public Guid RoleId { get; set; }
    public string Module { get; set; } = "";
    public bool CanView { get; set; }
    public bool CanEdit { get; set; }
    public bool CanCritical { get; set; }

    public AccessRole? Role { get; set; }
}

/// <summary>
/// Una excepción a su perfil para una sola persona: lo que puede en un módulo, en lugar de lo que dice su perfil.
/// </summary>
public class UserAccessException
{
    public Guid UserId { get; set; }
    public string Module { get; set; } = "";
    public Guid PropertyId { get; set; }

    /// <summary>Los tres en falso quitan el módulo.</summary>
    public bool CanView { get; set; }

    public bool CanEdit { get; set; }
    public bool CanCritical { get; set; }

    public string Reason { get; set; } = "";

    /// <summary>Quién la dio, sin clave foránea: su nombre se copia y la excepción sobrevive a su cuenta.</summary>
    public Guid? GrantedByUserId { get; set; }

    public string GrantedByName { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }

    /// <summary><c>null</c> = no vence. Al vencer vuelve sola a lo del perfil.</summary>
    public DateTime? ExpiresAtUtc { get; set; }

    public User? User { get; set; }
}

/// <summary>Una entrada de la bitácora de actividad del equipo.</summary>
public class AuditEntry
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>null</c> si la cuenta se borró después.</summary>
    public Guid? ActorUserId { get; set; }

    public string ActorName { get; set; } = "";
    public string ActorRole { get; set; } = "";

    /// <summary>Nombre corto del módulo: <c>Usuarios</c>, <c>Reservas</c>.</summary>
    public string Module { get; set; } = "";

    public string Action { get; set; } = "";
    public DateTime AtUtc { get; set; }
}

/// <summary>Refresh token emitido a un usuario, con trazabilidad de rotación.</summary>
public class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Hash, nunca el token en claro.</summary>
    public string TokenHash { get; set; } = "";

    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Token que lo sustituyó al rotar. Encadena la familia.</summary>
    public Guid? ReplacedByTokenId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public User? User { get; set; }
}
