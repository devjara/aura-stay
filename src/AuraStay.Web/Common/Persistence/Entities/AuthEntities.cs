using AuraStay.Web.Common.Domain;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Common.Persistence.Entities;

// Entidades de persistencia del esquema `auth`.
//
// Son clases mutables y planas a propósito: EF Core las materializa y las
// rastrea, y los records inmutables de los slices (Booking, ManualBlock,
// RateRule…) siguen siendo lo que consumen los componentes. Los servicios
// proyectan de estas a aquellos, así que la UI no carga con PropertyId,
// RowVersion ni IsDeleted.

/// <summary>Usuario del panel.</summary>
/// <remarks>
/// <para>
/// Hereda de <see cref="IdentityUser{TKey}"/>, así que de la clase base vienen
/// <c>Id</c>, <c>UserName</c>, <c>Email</c> (con sus versiones normalizadas),
/// <c>PasswordHash</c>, <c>SecurityStamp</c>, <c>ConcurrencyStamp</c>,
/// <c>LockoutEnd</c>, <c>AccessFailedCount</c> y <c>TwoFactorEnabled</c>.
/// </para>
/// <para>
/// <b>El sello de seguridad es el motivo de heredar.</b> Cambia al tocar la
/// contraseña, el rol, la propiedad o el estado, y el validador de la cookie
/// lo recomprueba cada pocos minutos: así desactivar a alguien <b>cierra su
/// sesión abierta</b>, que antes no pasaba. Lo rota solo
/// <c>SecurityStampInterceptor</c>, para que no dependa de que nadie se
/// acuerde.
/// </para>
/// <para>
/// <c>UserName</c> es el correo. El panel no tiene alias y mantener dos
/// identificadores para la misma persona solo crea la pregunta de cuál manda.
/// </para>
/// </remarks>
public class User : IdentityUser<Guid>
{
    /// <summary><c>null</c> solo para <see cref="UserRole.SuperAdmin"/>.</summary>
    public Guid? PropertyId { get; set; }

    /// <summary>Nombre para mostrar: «Gerencia», «Recepción».</summary>
    /// <remarks>
    /// Va aparte de <c>UserName</c>, que es el correo con el que se entra.
    /// Viaja en la sesión como <c>AuthClaims.FullName</c>.
    /// </remarks>
    public string FullName { get; set; } = "";

    /// <summary>
    /// Rol, como columna y no como tabla de Identity.
    /// </summary>
    /// <remarks>
    /// Son tres valores fijos del dominio, no un catálogo que alguien
    /// administre: <c>AspNetRoles</c> y <c>AspNetUserRoles</c> serían dos
    /// tablas y un JOIN para guardar un enum. Viaja en la sesión como
    /// <c>ClaimTypes.Role</c>, así que <c>[Authorize(Roles = …)]</c> funciona
    /// igual.
    /// </remarks>
    public UserRole Role { get; set; }

    /// <summary>
    /// Si no, no entra.
    /// </summary>
    /// <remarks>
    /// Se comprueba <b>después</b> de verificar la contraseña, nunca antes:
    /// avisar de «cuenta inactiva» a quien no la acertó revelaría que la
    /// cuenta existe. Y al cambiarlo se rota el sello de seguridad, que es lo
    /// que echa a quien ya estaba dentro.
    /// </remarks>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// El área de su puesto para las metas: decide qué plantilla le toca.
    /// </summary>
    /// <remarks>
    /// <c>null</c> mientras gerencia no la fije: entonces Admin y SuperAdmin
    /// cuentan como Gerencia y el resto como Recepción. No da permisos; los
    /// permisos siguen saliendo del perfil de acceso.
    /// </remarks>
    public AuraStay.Web.Features.Hospitality.Reporting.Models.TeamArea? TeamArea { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// El perfil de acceso: qué módulos ve, edita y en cuáles hace acciones críticas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Va <b>junto</b> a <see cref="Role"/>, sin sustituirlo. <c>Role</c> sigue
    /// siendo lo que viaja en la cookie y decide el alcance (SuperAdmin ve todas
    /// las propiedades). <c>AccessRoleId</c> decide los módulos. Al asignar el
    /// perfil de sistema «Administrador», <c>Role</c> pasa a <c>Admin</c>; con
    /// cualquier otro, a <c>Staff</c>.
    /// </para>
    /// <para>
    /// <c>null</c> en un Staff significa «sin acceso a ningún módulo», no
    /// «acceso a todo».
    /// </para>
    /// </remarks>
    public Guid? AccessRoleId { get; set; }

    /// <summary>
    /// El PIN de mostrador, cifrado como una contraseña. Nunca en claro.
    /// </summary>
    /// <remarks>
    /// Todavía no hay pantalla que entre con PIN: se guarda para cuando la haya.
    /// Cuatro dígitos son diez mil combinaciones, así que el hash solo impide
    /// leerlo de la base; la protección de verdad será el bloqueo por intentos.
    /// </remarks>
    public string? PinHash { get; set; }

    /// <summary>Cuándo se dio de alta con contraseña temporal. <c>null</c> en las cuentas sembradas.</summary>
    public DateTime? InvitedAtUtc { get; set; }

    public AccessRole? AccessRole { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}

/// <summary>Un perfil de acceso de la propiedad: «Recepción», «Bell Desk / Equipaje».</summary>
/// <remarks>
/// No es una tabla de roles de Identity: el rol de la cookie sigue siendo la
/// columna <see cref="User.Role"/>. Esto es el catálogo de permisos por
/// módulo que el administrador del hotel gestiona.
/// </remarks>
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
    /// <remarks>Uno por propiedad, garantizado por un índice único filtrado.</remarks>
    public bool IsSystem { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<AccessRoleGrant> Grants { get; set; } = [];
}

/// <summary>Una fila de la matriz: qué puede hacer un perfil en un módulo.</summary>
/// <remarks>
/// <c>Module</c> es una clave del catálogo en código
/// (<c>ModuleAccess.Modules</c>), no una FK: los módulos son código, no datos.
/// Un módulo sin fila es un módulo sin acceso.
/// </remarks>
public class AccessRoleGrant
{
    public Guid RoleId { get; set; }
    public string Module { get; set; } = "";
    public bool CanView { get; set; }
    public bool CanEdit { get; set; }
    public bool CanCritical { get; set; }

    public AccessRole? Role { get; set; }
}

/// <summary>Una entrada de la bitácora de actividad del equipo.</summary>
/// <remarks>
/// El nombre y el perfil del autor se copian al escribir: la bitácora tiene que
/// seguir diciendo quién fue aunque esa persona cambie de perfil o se borre.
/// </remarks>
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
/// <remarks>
/// Sigue siendo <b>solo tabla</b>: nada emite, hashea, rota ni valida un
/// token. Es el esqueleto reservado para las Minimal APIs públicas de las
/// cuatro pieles, que no tienen circuito y sí necesitarán portador. El panel
/// va con la cookie de Identity.
/// </remarks>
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
