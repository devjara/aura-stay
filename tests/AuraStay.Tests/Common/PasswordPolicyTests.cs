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
    public void The_rule_is_twelve_characters_and_three_classes(string? password, bool expected)
    {
        Assert.Equal(expected, PasswordPolicy.IsAcceptable(password, out _));
    }

    [Fact]
    public void Control_characters_are_rejected()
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
    public void An_absurdly_long_password_is_rejected()
    {
        var enorme = new string('x', PasswordPolicy.MaxLength + 1) + "A1!";

        Assert.False(PasswordPolicy.IsAcceptable(enorme, out _));
    }

    [Fact]
    public void Every_rejection_explains_why()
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
    public async Task The_Identity_validator_accepts_what_the_policy_accepts()
    {
        var result = await new AuraStayPasswordValidator()
            .ValidateAsync(null!, new User(), "Marea-Alta-2026!");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task The_Identity_validator_rejects_with_the_reason_inside()
    {
        var result = await new AuraStayPasswordValidator()
            .ValidateAsync(null!, new User(), "mareaaltados2026");

        Assert.False(result.Succeeded);

        var error = Assert.Single(result.Errors);
        Assert.Equal(PasswordPolicy.ErrorCode, error.Code);
        Assert.Contains("tres", error.Description, StringComparison.OrdinalIgnoreCase);
    }
}
