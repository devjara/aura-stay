using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Email;

/// <summary>
/// Quién firma los correos de una propiedad y qué dominios se aceptan.
/// </summary>
public sealed class EmailSenderRulesTests
{
    private const string Platform = "correo.aurastay.com";

    /// <summary>Sin dominio propio, firma con el de AuraStay y el nombre corto de la propiedad.</summary>
    [Fact]
    public void Without_a_domain_it_signs_with_the_platform_one()
    {
        var sender = EmailSenderRules.Resolve("Aura Cabañas", "aura-cabanas", null, Platform);

        Assert.Equal("\"Aura Cabañas\" <aura-cabanas@correo.aurastay.com>", sender.From);
        Assert.Null(sender.ReplyTo);
        Assert.False(sender.UsesCustomDomain);
    }

    /// <summary>
    /// El dominio propio solo se usa ya verificado: mientras falte el DNS,
    /// un correo desde él caería en spam o lo rechazaría el proveedor.
    /// </summary>
    [Theory]
    [InlineData(EmailDomainStatus.Pending, false)]
    [InlineData(EmailDomainStatus.Failed, false)]
    [InlineData(EmailDomainStatus.Verified, true)]
    public void The_own_domain_is_used_only_once_verified(EmailDomainStatus status, bool custom)
    {
        var settings = new E.PropertyEmailSettings
        {
            CustomDomain = "aura.mx",
            CustomLocalPart = "hola",
            DomainStatus = status,
            SenderName = "Aura Tulum",
            ReplyTo = " Recepcion@Aura.mx "
        };

        var sender = EmailSenderRules.Resolve("Aura Cabañas", "aura-cabanas", settings, Platform);

        Assert.Equal(custom, sender.UsesCustomDomain);
        Assert.Equal(custom ? "\"Aura Tulum\" <hola@aura.mx>" : "\"Aura Tulum\" <aura-cabanas@correo.aurastay.com>", sender.From);
        Assert.Equal("recepcion@aura.mx", sender.ReplyTo);
    }

    /// <summary>Se acepta el dominio como lo pegaría cualquiera, y se limpia.</summary>
    [Theory]
    [InlineData("aura.mx", "aura.mx")]
    [InlineData("  HTTPS://Aura-Cabanas.MX/contacto ", "aura-cabanas.mx")]
    [InlineData("reservas.hotel.com.mx.", "reservas.hotel.com.mx")]
    [InlineData("cabañas.mx", "xn--cabaas-zwa.mx")]
    public void Domains_are_cleaned(string input, string expected) =>
        Assert.Equal(expected, EmailSenderRules.NormalizeDomain(input, Platform));

    /// <summary>
    /// Lo que no es un dominio no se manda al proveedor, y el de AuraStay no
    /// lo puede reclamar una propiedad como suyo.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("hola@aura.mx")]
    [InlineData("-aura.mx")]
    [InlineData("aura..mx")]
    [InlineData("aura.m")]
    [InlineData("correo.aurastay.com")]
    [InlineData("hotel.correo.aurastay.com")]
    public void Bad_or_platform_domains_are_rejected(string input) =>
        Assert.Null(EmailSenderRules.NormalizeDomain(input, Platform));

    /// <summary>El nombre corto pasa a algo que vale antes de la arroba.</summary>
    [Theory]
    [InlineData("aura-cabanas", "aura-cabanas")]
    [InlineData("Cabañas del Mar", "cabanas-del-mar")]
    [InlineData("--", EmailSenderRules.FallbackLocalPart)]
    public void Slugs_become_local_parts(string slug, string expected) =>
        Assert.Equal(expected, EmailSenderRules.PlatformLocalPart(slug));

    /// <summary>Un nombre con comillas o saltos de línea no puede inyectar cabeceras.</summary>
    [Fact]
    public void Display_names_cannot_break_the_header() =>
        Assert.Equal("\"Hotel Bcc: x@y.com\"", EmailSenderRules.DisplayName("Hotel\r\n\"Bcc: x@y.com\"<>"));

    [Theory]
    [InlineData("reservas", true)]
    [InlineData("hola.reservas", true)]
    [InlineData(".hola", false)]
    [InlineData("ho..la", false)]
    [InlineData("hola reservas", false)]
    public void Local_parts_are_checked(string value, bool valid) =>
        Assert.Equal(valid, EmailSenderRules.IsValidLocalPart(value));
}
