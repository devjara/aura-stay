using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AuraStay.Web.Common.Persistence.Configurations;

/// <summary>
/// El usuario, encima de lo que ya configura Identity.
/// </summary>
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

        b.Property(x => x.UserName).HasMaxLength(150).IsRequired();
        b.Property(x => x.NormalizedUserName).HasMaxLength(150).IsRequired();
        b.Property(x => x.Email).HasMaxLength(150).IsRequired();
        b.Property(x => x.NormalizedEmail).HasMaxLength(150).IsRequired();

        b.Property(x => x.PasswordHash).HasMaxLength(255);

        b.Property(x => x.SecurityStamp).HasMaxLength(100);
        b.Property(x => x.ConcurrencyStamp).HasMaxLength(100).IsConcurrencyToken();
        b.Property(x => x.PhoneNumber).HasMaxLength(30);

        b.HasIndex(x => x.NormalizedUserName).IsUnique().HasDatabaseName("UX_Users_UserName");
        b.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("UX_Users_Email");

        b.ToTable("Users", "auth", t => t.HasCheckConstraint(
            "CK_Users_PropertyScope",
            "([Role] = 'SuperAdmin' AND [PropertyId] IS NULL) OR ([Role] <> 'SuperAdmin' AND [PropertyId] IS NOT NULL)"));

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Property(x => x.PinHash).HasMaxLength(255);
        b.Property(x => x.PinLockedAtUtc).HasColumnType("datetime2(3)");
        b.Property(x => x.CashFloat).HasPrecision(12, 2);
        b.Property(x => x.InvitedAtUtc).HasColumnType("datetime2(3)");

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
            t.HasCheckConstraint("CK_AccessRoleGrants_ViewFirst",
                "[CanView] = 1 OR ([CanEdit] = 0 AND [CanCritical] = 0)"));

        b.HasKey(x => new { x.RoleId, x.Module });
        b.Property(x => x.Module).HasMaxLength(40);

        b.HasOne(x => x.Role)
            .WithMany(x => x.Grants)
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class UserAccessExceptionConfiguration : IEntityTypeConfiguration<UserAccessException>
{
    public void Configure(EntityTypeBuilder<UserAccessException> b)
    {
        b.ToTable("UserAccessExceptions", "auth", t =>
            t.HasCheckConstraint("CK_UserAccessExceptions_ViewFirst",
                "[CanView] = 1 OR ([CanEdit] = 0 AND [CanCritical] = 0)"));

        b.HasKey(x => new { x.UserId, x.Module });
        b.Property(x => x.Module).HasMaxLength(40);
        b.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        b.Property(x => x.GrantedByName).HasMaxLength(150).IsRequired();
        b.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(3)").HasDefaultValueSql("SYSUTCDATETIME()");
        b.Property(x => x.ExpiresAtUtc).HasColumnType("datetime2(3)");

        b.HasIndex(x => x.PropertyId);

        b.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        b.HasOne<Property>()
            .WithMany()
            .HasForeignKey(x => x.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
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

        b.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

/// <summary>
/// Las tablas auxiliares de Identity, en el esquema <c>auth</c>.
/// </summary>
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

        b.HasOne<RefreshToken>()
            .WithMany()
            .HasForeignKey(x => x.ReplacedByTokenId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
