using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

/// <summary>
/// El usuario, encima de lo que ya configura Identity.
/// </summary>
/// <remarks>
/// <b>Se aplica después de <c>base.OnModelCreating</c></b>, así que lo de aquí
/// gana: Identity deja la tabla en <c>AspNetUsers</c> del esquema por defecto
/// y esto la devuelve a <c>auth.Users</c>, que es donde apuntan las claves
/// ajenas de bloqueos, reglas y reservas. Por eso la migración a Identity no
/// obliga a tocar ninguna de esas relaciones.
/// </remarks>
public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("Users", "auth");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Role).HasConversion(EnumMaps.UserRole).HasMaxLength(20).IsRequired();
        b.Property(x => x.TeamArea).HasConversion(EnumMaps.TeamArea).HasMaxLength(20);
        b.Property(x => x.LastLoginAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        // ── Columnas que vienen de IdentityUser ──

        b.Property(x => x.UserName).HasMaxLength(150).IsRequired();
        b.Property(x => x.NormalizedUserName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Email).HasMaxLength(150).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(150).IsRequired();

        // El hash de Identity v3 ocupa 84 caracteres en base64; 255 deja sitio
        // a un formato futuro sin otra migración.
        //
        // **Anulable a propósito**: «sin contraseña» es un estado legítimo y es
        // el que deja la semilla. Antes había un centinela de texto que no
        // verificaba nunca; ahora es NULL, que Identity ya entiende como que
        // esa cuenta no puede entrar. Un estado menos que inventar.
        b.Property(x => x.PasswordHash).HasMaxLength(255);

        b.Property(x => x.SecurityStamp).HasMaxLength(100);
        b.Property(x => x.ConcurrencyStamp).HasMaxLength(100).IsConcurrencyToken();
        b.Property(x => x.PhoneNumber).HasMaxLength(30);

        // Los dos índices son únicos en la base y no solo en código.
        //
        // `RequireUniqueEmail` de Identity lo valida su UserValidator, es
        // decir, en memoria y antes de insertar: dos altas simultáneas pasan
        // las dos. Identity deja el índice de correo SIN unicidad; aquí sí la
        // lleva, porque la única garantía de que no haya dos cuentas con el
        // mismo correo es la que da el motor.
        b.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UX_Users_UserName");
        b.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("UX_Users_Email");

        // Un Admin o Staff sin propiedad no puede ver nada, y un SuperAdmin con
        // propiedad fijada deja de ser global. La BD lo impide.
        b.ToTable("Users", "auth", t => t.HasCheckConstraint(
            "CK_Users_PropertyScope",
            "([Role] = 'SuperAdmin' AND [PropertyId] IS NULL) OR ([Role] <> 'SuperAdmin' AND [PropertyId] IS NOT NULL)"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.PinHash).HasMaxLength(255);
        b.Property(x => x.InvitedAtUtc).HasColumnType("datetime2(3)");

        // Restrict: un perfil con personas asignadas no se borra. La pantalla
        // pide reasignarlas primero, y la base lo garantiza.
        b.HasOne(x => x.AccessRole)
            .WithMany()
            .HasForeignKey(x => x.AccessRoleId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccessRoleConfiguration : IEntityTypeConfiguration<AccessRole>
{
    public void Configure(EntityTypeBuilder<AccessRole> b)
    {
        b.ToTable("AccessRoles", "auth");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.Name).HasMaxLength(70).IsRequired();
        b.Property(x => x.Description).HasMaxLength(180).IsRequired();
        b.Property(x => x.Color).HasMaxLength(20).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.Name }).IsUnique();

        // Un solo perfil de sistema por propiedad.
        b.HasIndex(x => x.PropertyId)
            .IsUnique()
            .HasFilter("[IsSystem] = 1")
            .HasDatabaseName("UX_AccessRoles_System");

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AccessRoleGrantConfiguration : IEntityTypeConfiguration<AccessRoleGrant>
{
    public void Configure(EntityTypeBuilder<AccessRoleGrant> b)
    {
        b.ToTable("AccessRoleGrants", "auth", t =>
            // Editar o hacer acciones críticas sin poder ver no tiene sentido.
            t.HasCheckConstraint("CK_AccessRoleGrants_ViewFirst",
                "[CanView] = 1 OR ([CanEdit] = 0 AND [CanCritical] = 0)"));

        b.HasKey(x => new { x.RoleId, x.Module });
        b.Property(x => x.Module).HasMaxLength(40);

        // Cascade: una fila de la matriz no significa nada sin su perfil.
        b.HasOne(x => x.Role)
            .WithMany(x => x.Grants)
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> b)
    {
        b.ToTable("AuditEntries", "auth");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.ActorName).HasMaxLength(150).IsRequired();
        b.Property(x => x.ActorRole).HasMaxLength(70).IsRequired();
        b.Property(x => x.Module).HasMaxLength(40).IsRequired();
        b.Property(x => x.Action).HasMaxLength(500).IsRequired();
        b.Property(x => x.AtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => new { x.PropertyId, x.AtUtc });

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        // SetNull: borrar una cuenta no borra lo que hizo. El nombre copiado
        // sigue diciendo quién fue.
        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

/// <summary>
/// Las tablas auxiliares de Identity, en el esquema <c>auth</c>.
/// </summary>
/// <remarks>
/// <para>
/// Se renombran de <c>AspNetUser*</c> a nombres del proyecto y se mueven al
/// esquema donde vive el resto de la autenticación. No es cosmética: el
/// <c>AppDbContext</c> es multi-esquema por diseño y dejar tres tablas con
/// prefijo de framework en el esquema por defecto rompe esa lectura.
/// </para>
/// <para>
/// <b>No hay tablas de roles</b>, porque el contexto hereda de
/// <c>IdentityUserContext</c> y no de <c>IdentityDbContext</c>: el rol es una
/// columna con tres valores del dominio.
/// </para>
/// <para>
/// <c>UserTokens</c> está vacía hoy y es la que usarán los tokens de
/// restablecimiento cuando exista el módulo de notificaciones;
/// <c>UserLogins</c> la necesita el almacén de Identity y queda lista si
/// alguna vez entra un acceso con proveedor externo.
/// </para>
/// </remarks>
public sealed class IdentityUserClaimConfiguration : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> b) =>
        b.ToTable("UserClaims", "auth");
}

public sealed class IdentityUserLoginConfiguration : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> b) =>
        b.ToTable("UserLogins", "auth");
}

public sealed class IdentityUserTokenConfiguration : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> b) =>
        b.ToTable("UserTokens", "auth");
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("RefreshTokens", "auth");

        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();

        b.Property(x => x.TokenHash).HasMaxLength(255).IsRequired();
        b.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.RevokedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");

        b.HasIndex(x => x.TokenHash).IsUnique();

        b.HasOne(x => x.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Autorreferencia para seguir la familia de tokens rotados. Restrict:
        // borrar un token no debe arrastrar al que lo sustituyó.
        b.HasOne<RefreshToken>()
            .WithMany()
            .HasForeignKey(x => x.ReplacedByTokenId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
