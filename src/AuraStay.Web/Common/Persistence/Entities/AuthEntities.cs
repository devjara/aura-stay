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

    public DateTime? LastLoginAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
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
