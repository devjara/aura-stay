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
/// <remarks>
/// Ninguna prueba abre una conexión. Los claims salen de un método puro, y el
/// rastreador de cambios de EF Core funciona sin base de datos, así que la
/// regla del interceptor se puede comprobar entera llamándolo a mano.
/// </remarks>
public class IdentitySessionTests
{
    private static readonly Guid Hotel = new("0199c0de-0000-7000-8000-000000000001");

    private static User Usuario(UserRole role = UserRole.Admin, Guid? propertyId = null) => new()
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

    // ── Los claims del dominio ──

    [Fact]
    public void La_sesion_lleva_nombre_rol_y_propiedad()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(Usuario()).ToList();

        Assert.Equal("Gerencia", claims.Single(c => c.Type == AuthClaims.FullName).Value);
        Assert.Equal("Admin", claims.Single(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal(Hotel.ToString(), claims.Single(c => c.Type == AuthClaims.PropertyId).Value);
    }

    /// <summary>
    /// El nombre para mostrar NO pisa <c>ClaimTypes.Name</c>, que Identity
    /// reserva para <c>UserName</c> —aquí el correo—. Son dos cosas distintas.
    /// </summary>
    [Fact]
    public void El_nombre_para_mostrar_no_pisa_el_de_Identity()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(Usuario()).ToList();

        Assert.DoesNotContain(claims, c => c.Type == ClaimTypes.Name);
    }

    [Fact]
    public void Un_SuperAdmin_viaja_SIN_claim_de_propiedad()
    {
        var claims = AuraStayClaimsFactory.DomainClaims(Usuario(UserRole.SuperAdmin)).ToList();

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
    public void El_aislamiento_lee_lo_que_la_fabrica_escribe(UserRole role)
    {
        var user = Usuario(role);
        var principal = Principal(user);

        var scope = SessionTenantContext.ReadScope(principal);

        Assert.Equal(Hotel, scope.PropertyId);
        Assert.False(scope.IsSuperAdmin);
    }

    [Fact]
    public void El_aislamiento_reconoce_al_SuperAdmin_de_la_fabrica()
    {
        var scope = SessionTenantContext.ReadScope(Principal(Usuario(UserRole.SuperAdmin)));

        Assert.True(scope.IsSuperAdmin);
        Assert.Null(scope.PropertyId);
    }

    // ── El sello de seguridad ──

    [Theory]
    [InlineData(nameof(User.IsActive))]
    [InlineData(nameof(User.Role))]
    [InlineData(nameof(User.PropertyId))]
    public void Cambiar_algo_vigilado_rota_el_sello(string campo)
    {
        var user = Usuario();
        using var db = Base();

        db.Attach(user);

        switch (campo)
        {
            case nameof(User.IsActive): user.IsActive = false; break;
            case nameof(User.Role): user.Role = UserRole.Staff; break;
            case nameof(User.PropertyId): user.PropertyId = Guid.NewGuid(); break;
        }

        Assert.Equal(1, Interceptor().Rotate(db));
        Assert.NotEqual("SELLO-INICIAL", user.SecurityStamp);
    }

    [Fact]
    public void Cambiar_algo_inocuo_NO_rota_el_sello()
    {
        var user = Usuario();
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
    /// <remarks>
    /// El almacén de Identity actualiza con <c>Context.Update(user)</c>, que
    /// marca la entidad <b>entera</b> como modificada. Mirando solo
    /// <c>IsModified</c>, cada intento fallido de contraseña —que únicamente
    /// incrementa el contador— parecería un cambio de rol, de propiedad y de
    /// estado a la vez, y le cerraría al usuario sus otras sesiones por
    /// equivocarse al teclear.
    /// </remarks>
    [Fact]
    public void Un_intento_fallido_NO_cierra_las_demas_sesiones()
    {
        var user = Usuario();
        using var db = Base();

        db.Attach(user);
        db.Update(user);                 // como hace el almacén de Identity
        user.AccessFailedCount += 1;     // lo único que cambia de verdad

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-INICIAL", user.SecurityStamp);
    }

    /// <summary>
    /// Si Identity ya rotó el sello —lo hace al cambiar la contraseña— no se
    /// vuelve a tocar: dos rotaciones no son más seguras que una, y pisar la
    /// suya ocultaría lo que hizo.
    /// </summary>
    [Fact]
    public void No_se_pisa_el_sello_que_ya_roto_Identity()
    {
        var user = Usuario();
        using var db = Base();

        db.Attach(user);
        user.PasswordHash = "AQAAAAI...nuevo";
        user.SecurityStamp = "SELLO-DE-IDENTITY";

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-DE-IDENTITY", user.SecurityStamp);
    }

    [Fact]
    public void Un_usuario_recien_insertado_no_necesita_rotacion()
    {
        var user = Usuario();
        using var db = Base();

        db.Add(user);

        Assert.Equal(0, Interceptor().Rotate(db));
        Assert.Equal("SELLO-INICIAL", user.SecurityStamp);
    }

    [Fact]
    public void Sin_contexto_no_hace_nada()
    {
        Assert.Equal(0, Interceptor().Rotate(null));
    }

    // ── Andamios ──

    private static ClaimsPrincipal Principal(User user)
    {
        // Se imita lo que monta la clase base de la fábrica: el identificador,
        // el nombre de usuario (el correo) y el sello. Encima van los del
        // dominio, que son los que se están probando.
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
            // Cadena de conexión inerte: el rastreador de cambios no abre
            // ninguna conexión, y estas pruebas no llaman a SaveChanges.
            .UseSqlServer("Server=no-se-usa;Database=no-se-usa;Trusted_Connection=True")
            .Options;

        return new AppDbContext(options, new SystemTenantContext());
    }
}
