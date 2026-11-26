using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Auth.Identity;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// La política de contraseña y su conexión con Identity.
/// </summary>
/// <remarks>
/// Ya no se prueba el hasheo: lo hace ASP.NET Core Identity. Lo que sigue
/// siendo nuestro es <b>qué contraseña se acepta</b>, que no es la regla de
/// Identity —«tres clases de cuatro» en vez de «todas»— y por tanto sí hay que
/// comprobarla.
/// </remarks>
public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Marea-Alta-2026!", true)]
    [InlineData("marea alta 2026", true)]      // minúsculas + dígitos + espacio = 3 clases
    [InlineData("MareaAlta2026", true)]        // minúsculas + mayúsculas + dígitos
    [InlineData("mareaaltados2026", false)]    // solo minúsculas y dígitos
    [InlineData("MAREA-ALTA-DOS!", false)]     // mayúsculas y símbolos
    [InlineData("Corta-1", false)]             // 7 caracteres
    [InlineData("", false)]
    [InlineData(null, false)]
    public void La_regla_es_doce_caracteres_y_tres_clases(string? password, bool expected)
    {
        Assert.Equal(expected, PasswordPolicy.IsAcceptable(password, out _));
    }

    [Fact]
    public void Los_caracteres_de_control_se_rechazan()
    {
        Assert.False(PasswordPolicy.IsAcceptable("Marea\0Alta-2026!", out var problem));
        Assert.Contains("control", problem, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// El tope no es por seguridad sino por servicio: PBKDF2 procesa toda la
    /// entrada, así que una contraseña de un megabyte sería una denegación de
    /// servicio barata de provocar.
    /// </summary>
    [Fact]
    public void Una_contrasenia_descomunal_se_rechaza()
    {
        var enorme = new string('x', PasswordPolicy.MaxLength + 1) + "A1!";

        Assert.False(PasswordPolicy.IsAcceptable(enorme, out _));
    }

    [Fact]
    public void Cada_rechazo_explica_por_que()
    {
        Assert.False(PasswordPolicy.IsAcceptable("abc", out var problem));
        Assert.False(string.IsNullOrWhiteSpace(problem));

        Assert.True(PasswordPolicy.IsAcceptable("Marea-Alta-2026!", out var ninguno));
        Assert.Null(ninguno);
    }

    // ── La conexión con Identity ──

    /// <summary>
    /// El validador traduce la política a un <c>IdentityResult</c>, que es
    /// como la ve <c>UserManager</c>. El <c>UserManager</c> no se usa, por eso
    /// se pasa nulo.
    /// </summary>
    [Fact]
    public async Task El_validador_de_Identity_acepta_lo_que_acepta_la_politica()
    {
        var result = await new AuraStayPasswordValidator()
            .ValidateAsync(null!, new User(), "Marea-Alta-2026!");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task El_validador_de_Identity_rechaza_con_el_motivo_dentro()
    {
        var result = await new AuraStayPasswordValidator()
            .ValidateAsync(null!, new User(), "mareaaltados2026");

        Assert.False(result.Succeeded);

        var error = Assert.Single(result.Errors);
        Assert.Equal(PasswordPolicy.ErrorCode, error.Code);
        Assert.Contains("tres", error.Description, StringComparison.OrdinalIgnoreCase);
    }
}
