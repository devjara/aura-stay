using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

// Entidades de persistencia del esquema `auth`.
//
// Son clases mutables y planas a propósito: EF Core las materializa y las
// rastrea, y los records inmutables de los slices (Booking, ManualBlock,
// RateRule…) siguen siendo lo que consumen los componentes. Los servicios
// proyectan de estas a aquellos, así que la UI no carga con PropertyId,
// RowVersion ni IsDeleted.

/// <summary>Usuario del panel.</summary>
public class User
{
    public Guid Id { get; set; }

    /// <summary><c>null</c> solo para <see cref="UserRole.SuperAdmin"/>.</summary>
    public Guid? PropertyId { get; set; }

    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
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
