using AuraStay.Web.Common.Email;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>
/// Los correos redactados: marca de la propiedad, enlace y nada sin escapar.
/// </summary>
public sealed class EmailTemplatesTests
{
    private const string Link = "https://panel.aura.mx/account/set-password?uid=1&token=a%2Bb";

    /// <summary>La invitación lleva el nombre, el perfil y el enlace, en HTML y en texto plano.</summary>
    [Fact]
    public void The_invitation_carries_name_role_and_link()
    {
        var mail = EmailTemplates.StaffInvitation(new("Aura Cabañas", "#336699", null), "Mariana López", "Recepción", Link);

        Assert.Equal("Tu acceso al panel de Aura Cabañas", mail.Subject);
        Assert.Contains("Hola, Mariana", mail.Html);
        Assert.Contains("Recepción", mail.Html);
        Assert.Contains("href=\"https://panel.aura.mx/account/set-password?uid=1&amp;token=a%2Bb\"", mail.Html);
        Assert.Contains("#336699", mail.Html);
        Assert.Contains(Link, mail.Text);
        Assert.Contains("24 horas", mail.Text);
    }

    /// <summary>Lo que escribe la gente no puede meter marcado en el correo.</summary>
    [Fact]
    public void Names_are_escaped()
    {
        var mail = EmailTemplates.PasswordReset(new("<b>Hotel</b>", null, null), "<script>x</script>", Link);

        Assert.DoesNotContain("<script>", mail.Html);
        Assert.DoesNotContain("<b>Hotel</b>", mail.Html);
        Assert.Contains("&lt;b&gt;Hotel&lt;/b&gt;", mail.Html);
    }

    /// <summary>
    /// Un color que no es <c>#RRGGBB</c> no entra al estilo, y un logo que no
    /// es https absoluto se cambia por el nombre.
    /// </summary>
    [Fact]
    public void Color_and_logo_are_only_used_when_safe()
    {
        var mail = EmailTemplates.PasswordReset(new("Aura", "red;background:url(x)", "/branding/x/logo/wide"), "Ana", Link);

        Assert.Contains(EmailBrand.DefaultColor, mail.Html);
        Assert.DoesNotContain("url(x)", mail.Html);
        Assert.DoesNotContain("<img", mail.Html);

        var withLogo = EmailTemplates.PasswordReset(new("Aura", null, "https://panel.aura.mx/branding/x/logo/wide?v=1"), "Ana", Link);
        Assert.Contains("<img src=\"https://panel.aura.mx/branding/x/logo/wide?v=1\"", withLogo.Html);
    }

    /// <summary>Sin nombre, el saludo no queda a medias.</summary>
    [Fact]
    public void A_missing_name_still_greets() =>
        Assert.Contains(">Hola<", EmailTemplates.PasswordReset(new("Aura", null, null), "  ", Link).Html);
}
