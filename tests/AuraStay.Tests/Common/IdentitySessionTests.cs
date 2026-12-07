using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Auth.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// Las dos piezas de Identity que son nuestras: los claims de la sesión y la
/// rotación del sello de seguridad.
/// </summary>
public class IdentitySessionTests
{
    private static readonly Guid Hotel = new("0199c0de-0000-7000-8000-000000000001");

    private static User CreateUser(UserRole role = UserRole.Admin, Guid? propertyId = null) => new()
    {
        Id = Guid.NewGuid(),
        PropertyId = propertyId ?? (role == UserRole.SuperAdmin ? null : Hotel),
        FullName = "Gerencia",
        UserName = "gerencia@aura-cabanas.test",
        Email = "gerencia@aura-cabanas.test",
        Role = role,
        IsActive = true,
        SecurityStamp = "SELLO-INICIAL",
        ConcurrencyStamp = Guid.NewGuid().ToString()
    };

    [Fact]
    public void The_session_carries_name_role_and_property()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(CreateUser()).ToList();

        Assert.Equal("Gerencia", claims.Single(c => c.Type == AuthClaims.FullName).Value);
        Assert.Equal("Admin", claims.Single(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal(Hotel.ToString(), claims.Single(c => c.Type == AuthClaims.PropertyId).Value);
    }

    /// <summary>
    /// El nombre para mostrar NO pisa <c>ClaimTypes.Name</c>, que Identity
    /// reserva para <c>UserName</c> —aquí el correo—. Son dos cosas distintas.
    /// </summary>
    [Fact]
    public void The_display_name_does_not_overwrite_the_Identity_one()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(CreateUser()).ToList();

        Assert.DoesNotContain(claims, c => c.Type == ClaimTypes.Name);
    }

    [Fact]
    public void A_SuperAdmin_travels_WITHOUT_a_property_claim()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(CreateUser(UserRole.SuperAdmin)).ToList();

        Assert.DoesNotContain(claims, c => c.Type == AuthClaims.PropertyId);
        Assert.Equal("SuperAdmin", claims.Single(c => c.Type == ClaimTypes.Role).Value);
    }

    /// <summary>
    /// Lo que de verdad importa: que lo que escribe la fábrica sea lo que lee
    /// el aislamiento multi-propiedad. Son dos clases distintas y nada obliga
    /// a que coincidan, salvo esta prueba.
    /// </summary>
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Staff)]
    public void Isolation_reads_what_the_claims_factory_writes(UserRole role)
    {
        var user = CreateUser(role);
        var principal = Principal(user);

        var scope = SessionTenantContext.ReadScope(principal);

        Assert.Equal(Hotel, scope.PropertyId);
        Assert.False(scope.IsSuperAdmin);
    }

    [Fact]
    public void Isolation_recognises_the_SuperAdmin_from_the_factory()
    {
        var scope = SessionTenantContext.ReadScope(Principal(CreateUser(UserRole.SuperAdmin)));

        Assert.True(scope.IsSuperAdmin);
        Assert.Null(scope.PropertyId);
    }

    [Theory]
    [InlineData(nameof(User.IsActive))]
    [InlineData(nameof(User.Role))]
    [InlineData(nameof(User.PropertyId))]
    [InlineData(nameof(User.AccessRoleId))]
    public void Changing_a_watched_field_rotates_the_security_stamp(string campo)
    {
        var user = CreateUser();
        using var db = Base();

        db.Attach(user);

        switch (campo)
        {
            case nameof(User.IsActive): user.IsActive = false; break;
            case nameof(User.Role): user.Role = UserRole.Staff; break;
            case nameof(User.PropertyId): user.PropertyId = Guid.NewGuid(); break;
            case nameof(User.AccessRoleId): user.AccessRoleId = Guid.NewGuid(); break;
        }

        Assert.Equal(1, Interceptor().Rotate(db));
        Assert.NotEqual("SELLO-INICIAL", user.SecurityStamp);
    }

    [Fact]
    public void Changing_a_harmless_field_does_NOT_rotate_the_stamp()
    {
        var user = CreateUser();
        using var db = Base();

        db.Attach(user);
        user.FullName = "Gerencia General";
        user.LastLoginAtUtc = DateTime.UtcNow;

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-INICIAL", user.SecurityStamp);
    }

    /// <summary>
    /// El caso que hunde la versión ingenua de este interceptor.
    /// </summary>
    [Fact]
    public void A_failed_attempt_does_NOT_close_the_other_sessions()
    {
        var user = CreateUser();
        using var db = Base();

        db.Attach(user);
        db.Update(user);
        user.AccessFailedCount += 1;

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-INICIAL", user.SecurityStamp);
    }

    /// <summary>
    /// Si Identity ya rotó el sello —lo hace al cambiar la contraseña— no se
    /// vuelve a tocar: dos rotaciones no son más seguras que una, y pisar la
    /// suya ocultaría lo que hizo.
    /// </summary>
    [Fact]
    public void The_stamp_Identity_already_rotated_is_not_overwritten()
    {
        var user = CreateUser();
        using var db = Base();

        db.Attach(user);
        user.PasswordHash = "AQAAAAI...nuevo";
        user.SecurityStamp = "SELLO-DE-IDENTITY";

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-DE-IDENTITY", user.SecurityStamp);
    }

    [Fact]
    public void A_freshly_inserted_user_needs_no_rotation()
    {
        var user = CreateUser();
        using var db = Base();

        db.Add(user);

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-INICIAL", user.SecurityStamp);
    }

    [Fact]
    public void Without_a_context_it_does_nothing()
    {
        Assert.Equal(0, Interceptor().Rotate(null));
    }

    private static ClaimsPrincipal Principal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName!),
            new(ClaimTypes.Email, user.Email!),
            new("AspNet.Identity.SecurityStamp", user.SecurityStamp!)
        };

        claims.AddRange(AuraStayClaimsFactory.DomainClaims(user));

        return new ClaimsPrincipal(
            new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme));
    }

    private static SecurityStampInterceptor Interceptor() =>
        new(NullLogger<SecurityStampInterceptor>.Instance);

    private static AppDbContext Base()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=no-se-usa;Database=no-se-usa;Trusted_Connection=True")
            .Options;

        return new AppDbContext(options, new SystemTenantContext());
    }
}
