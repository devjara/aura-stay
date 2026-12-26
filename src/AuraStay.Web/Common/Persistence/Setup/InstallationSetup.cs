using System.Globalization;
using AuraStay.Web.Common.Security;
using System.Text;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Persistence.Setup;

/// <summary>
/// Deja lista una base <b>limpia</b>: aplica las migraciones y crea solo lo
/// imprescindible para poder entrar. Es lo que corre <c>--setup</c>.
/// </summary>
public static class InstallationSetup
{
    /// <summary>Cómo terminó la preparación.</summary>
    public enum Outcome
    {
        /// <summary>Base preparada: falta la contraseña del administrador.</summary>
        Installed,

        /// <summary>Ya había una propiedad: no se tocó nada.</summary>
        AlreadyInstalled
    }

    /// <summary>
    /// Migra la base y, si está vacía, crea la propiedad y su administrador.
    /// </summary>
    public static async Task<Outcome> RunAsync(
        AppDbContext db,
        string businessName,
        string adminEmail,
        TimeProvider clock,
        CancellationToken ct = default)
    {
        var name = businessName.Trim();
        var email = adminEmail.Trim().ToLowerInvariant();

        if (name.Length is 0 or > 150)
            throw new ArgumentException("El nombre del negocio es obligatorio y admite hasta 150 caracteres.", nameof(businessName));

        if (!IsEmail(email))
            throw new ArgumentException("El correo del administrador no es válido.", nameof(adminEmail));

        var slug = SlugFor(name);

        if (slug.Length == 0)
            throw new ArgumentException("El nombre del negocio necesita al menos una letra o un número.", nameof(businessName));

        await db.Database.MigrateAsync(ct);

        if (await db.Properties.AnyAsync(ct))
            return Outcome.AlreadyInstalled;

        var now = clock.GetUtcNow().UtcDateTime;
        var propertyId = Guid.CreateVersion7();

        db.Properties.Add(new E.Property
        {
            Id = propertyId,
            Name = name,
            Slug = slug,
            ThemeKey = "aura-cabanas",
            DefaultCurrency = "MXN",
            DefaultLanguage = "es",
            BookingCodeLetters = BookingCodeFormat.Suggest(name),
            TaxRatePercent = 16.00m,
            DepositPercent = 30.00m,
            LongStayMinNights = 7,
            LongStayPercent = 8m,
            WhatsAppEnabled = false,
            CheckInTime = new TimeOnly(15, 0),
            CheckOutTime = new TimeOnly(12, 0),
            IsActive = true
        });

        db.PropertyModules.AddRange(
            new E.PropertyModule { PropertyId = propertyId, ModuleKey = "hospitality", IsEnabled = true },
            new E.PropertyModule { PropertyId = propertyId, ModuleKey = "cms", IsEnabled = false },
            new E.PropertyModule { PropertyId = propertyId, ModuleKey = "events", IsEnabled = false },
            new E.PropertyModule { PropertyId = propertyId, ModuleKey = "restaurant", IsEnabled = false },
            new E.PropertyModule { PropertyId = propertyId, ModuleKey = "notifications", IsEnabled = false });

        var adminRole = new E.AccessRole
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            Name = "Administrador",
            Description = "Acceso completo y administración de la propiedad",
            Color = "primary",
            IsSystem = true,
            CreatedAtUtc = now
        };

        db.AccessRoles.Add(adminRole);
        db.AccessRoles.AddRange(RoleTemplates.All.Select(t => t.ToRole(propertyId, now)));

        db.Users.Add(Account(Guid.CreateVersion7(), propertyId, "Administrador", email, UserRole.Admin, active: true, adminRole.Id, now));

        db.Users.Add(Account(SystemIds.SystemUser, propertyId, "Sistema", "sistema@aurastay.invalid", UserRole.Staff, active: false, accessRoleId: null, now));

        await db.SaveChangesAsync(ct);

        return Outcome.Installed;
    }

    /// <summary>
    /// La dirección corta de la propiedad: minúsculas, sin acentos y con
    /// guiones. «Cabañas El Mirador» da <c>cabanas-el-mirador</c>.
    /// </summary>
    public static string SlugFor(string name)
    {
        var plain = new StringBuilder();

        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;

            plain.Append(char.IsAsciiLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }

        var slug = string.Join('-', plain.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));

        return slug.Length > 100 ? slug[..100].TrimEnd('-') : slug;
    }

    private static bool IsEmail(string email)
    {
        var at = email.IndexOf('@');

        return email.Length <= 256 && at > 0 && at == email.LastIndexOf('@')
               && email.IndexOf('.', at) > at + 1 && !email.EndsWith('.') && !email.Any(char.IsWhiteSpace);
    }

    /// <summary>
    /// Una cuenta construida a mano, con lo que Identity
    /// rellenaría solo. Sin contraseña: la pone <c>--setup</c> justo después,
    /// por <c>AuthService.SetPasswordAsync</c>, que aplica la política.
    /// </summary>
    private static E.User Account(Guid id, Guid propertyId, string fullName, string email, UserRole role,
        bool active, Guid? accessRoleId, DateTime now)
    {
        var normalized = email.ToUpperInvariant();

        return new E.User
        {
            Id = id,
            PropertyId = propertyId,
            FullName = fullName,
            UserName = email,
            NormalizedUserName = normalized,
            Email = email,
            NormalizedEmail = normalized,
            EmailConfirmed = true,
            PasswordHash = null,
            Role = role,
            IsActive = active,
            AccessRoleId = accessRoleId,
            LockoutEnabled = true,
            CreatedAtUtc = now,
            SecurityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant(),
            ConcurrencyStamp = Guid.NewGuid().ToString()
        };
    }
}
