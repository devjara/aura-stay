using AuraStay.Web.Features.Cms.Sections.Models;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// Las reglas del contenido de una sección, sin base.
/// </summary>
public sealed class SectionRulesTests
{
    /// <summary>
    /// Un enlace solo puede llevar a una ruta del sitio, a un ancla o a una
    /// dirección web; nada que ejecute código ni salte a otro servidor.
    /// </summary>
    [Theory]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,hello", false)]
    [InlineData("//example.com", false)]
    [InlineData("/\\example.com", false)]
    [InlineData("https://example.com/reservar", true)]
    [InlineData("/unidades", true)]
    [InlineData("#motor", true)]
    public void Link_validation_keeps_destinations_safe(string link, bool valid) =>
        Assert.Equal(valid, SectionRules.IsSafeLink(link));

    /// <summary>
    /// Fechas al revés, textos largos y tipos desconocidos no pasan.
    /// </summary>
    [Fact]
    public void Invalid_dates_lengths_and_unknown_types_cannot_be_saved()
    {
        var content = new SectionContent { Headline = new string('x', 71), StartsOn = new(2030, 2, 2), EndsOn = new(2030, 1, 1) };

        Assert.True(SectionRules.Validate("unknown", content, true).Count >= 3);
    }
}
