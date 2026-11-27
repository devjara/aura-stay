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
/// <remarks>
/// <c>BookingStatusHistory.ChangedByUserId</c> y
/// <c>Payment.RecordedByUserId</c> son anulables con un significado concreto:
/// <c>null</c> quiere decir «no fue una persona». Por eso lo que importa aquí
/// no es solo que el id se lea bien, sino que <b>ante la duda salga
/// <c>null</c></b> y no un GUID inventado.
/// </remarks>
public class SessionUserTests
{
    [Fact]
    public void Una_sesion_normal_entrega_su_id()
    {
        var id = Guid.CreateVersion7();

        Assert.Equal(id, SessionUser.ReadId(Principal((ClaimTypes.NameIdentifier, id.ToString()))));
    }

    [Fact]
    public void Sin_sesion_no_hay_id()
    {
        Assert.Null(SessionUser.ReadId(null));
        Assert.Null(SessionUser.ReadId(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-soy-un-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Un_id_que_no_sirve_se_descarta(string value)
    {
        Assert.Null(SessionUser.ReadId(Principal((ClaimTypes.NameIdentifier, value))));
    }

    /// <summary>
    /// Dos ids en la misma sesión no es un caso de uso: es una sesión mal
    /// construida. No se elige uno, igual que con la claim de propiedad.
    /// </summary>
    [Fact]
    public void Dos_ids_en_la_misma_sesion_no_eligen_ninguno()
    {
        var principal = Principal(
            (ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()),
            (ClaimTypes.NameIdentifier, Guid.CreateVersion7().ToString()));

        Assert.Null(SessionUser.ReadId(principal));
    }

    [Fact]
    public void El_nombre_sale_de_la_claim_del_dominio()
    {
        var principal = Principal((AuthClaims.FullName, "Gerencia Aura"));

        Assert.Equal("Gerencia Aura", SessionUser.ReadFullName(principal));
    }

    [Fact]
    public void Un_nombre_vacio_cuenta_como_ausente()
    {
        Assert.Null(SessionUser.ReadFullName(Principal((AuthClaims.FullName, "   "))));
        Assert.Null(SessionUser.ReadFullName(Principal((ClaimTypes.Role, "Admin"))));
    }

    /// <summary>
    /// Lo que la fábrica de Identity escribe es lo que esto lee.
    /// </summary>
    /// <remarks>
    /// Es la misma comprobación que ya existe para el alcance de datos, y por
    /// el mismo motivo: al rotar el sello de seguridad el principal se
    /// <b>regenera</b> con esa fábrica. Si el id viniera de otro sitio,
    /// desaparecería a los cinco minutos y la bitácora empezaría a decir que
    /// los check-ins los hacía la web.
    /// </remarks>
    [Fact]
    public void Lee_el_id_que_la_fabrica_de_claims_escribe()
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            FullName = "Gerencia Aura",
            Role = D.UserRole.Admin,
            PropertyId = Guid.CreateVersion7()
        };

        // DomainClaims no incluye el id: ese lo pone la clase base de la
        // fábrica, con el tipo de claim de IdentityOptions. Se compone aquí la
        // identidad igual que queda en la cookie.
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
