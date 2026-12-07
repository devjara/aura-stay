using System.Security.Claims;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Auth.Identity;
using AuraStay.Web.Common.Persistence.Entities;
using Xunit;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Tests.Common;

/// <summary>
/// Quién firma la bitácora de reservas.
/// </summary>
public class SessionUserTests
{
    [Fact]
    public void A_normal_session_hands_over_its_id()
    {
        var id = Guid.CreateVersion7();

        Assert.Equal(id, SessionUser.ReadId(Principal((ClaimTypes.NameIdentifier, id.ToString()))));
    }

    [Fact]
    public void With_no_session_there_is_no_id()
    {
        Assert.Null(SessionUser.ReadId(null));
        Assert.Null(SessionUser.ReadId(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-soy-un-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void An_unusable_id_is_discarded(string value)
    {
        Assert.Null(SessionUser.ReadId(Principal((ClaimTypes.NameIdentifier, value))));
    }

    /// <summary>
    /// Dos ids en la misma sesión no es un caso de uso: es una sesión mal
    /// construida. No se elige uno, igual que con la claim de propiedad.
    /// </summary>
    [Fact]
    public void Two_ids_in_the_same_session_pick_neither()
    {
        var principal = Principal(
            (ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()),
            (ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()));

        Assert.Null(SessionUser.ReadId(principal));
    }

    [Fact]
    public void The_name_comes_from_the_domain_claim()
    {
        var principal = Principal((AuthClaims.FullName, "Gerencia Aura"));

        Assert.Equal("Gerencia Aura", SessionUser.ReadFullName(principal));
    }

    [Fact]
    public void An_empty_name_counts_as_absent()
    {
        Assert.Null(SessionUser.ReadFullName(Principal((AuthClaims.FullName, "   "))));
        Assert.Null(SessionUser.ReadFullName(Principal((ClaimTypes.Role, "Admin"))));
    }

    /// <summary>
    /// Lo que la fábrica de Identity escribe es lo que esto lee.
    /// </summary>
    [Fact]
    public void It_reads_the_id_the_claims_factory_writes()
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = "Gerencia Aura",
            Role = D.UserRole.Admin,
            PropertyId = Guid.CreateVersion7()
        };

        var claims = AuraStayClaimsFactory.DomainClaims(user).ToList();
        claims.Add(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Identity.Application"));

        Assert.Equal(user.Id, SessionUser.ReadId(principal));
        Assert.Equal("Gerencia Aura", SessionUser.ReadFullName(principal));
    }

    private static ClaimsPrincipal Principal(params (string Type, string Value)[] claims) =>
        new(new ClaimsIdentity(
            claims.Select(c => new Claim(c.Type, c.Value)),
            authenticationType: "Cookies"));
}
