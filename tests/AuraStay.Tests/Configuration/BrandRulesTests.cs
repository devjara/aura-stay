using AuraStay.Web.Features.Configuration.Appearance.Services;
using Xunit;

namespace AuraStay.Tests.Configuration;

/// <summary>
/// Las reglas de la marca que no tocan la base: el color, su contraste y
/// qué archivo vale como logo.
/// </summary>
public sealed class BrandRulesTests
{
    /// <summary>
    /// Se acepta como lo escriba la gente (con o sin almohadilla, corto,
    /// minúsculas) y se guarda siempre igual: es lo que exige la base.
    /// </summary>
    [Theory]
    [InlineData("#0f766e", "#0F766E")]
    [InlineData("0F766E", "#0F766E")]
    [InlineData("  #abc ", "#AABBCC")]
    [InlineData("fff", "#FFFFFF")]
    public void A_color_is_normalized_to_upper_case_hex(string input, string expected)
    {
        Assert.True(BrandRules.TryNormalizeColor(input, out var color));
        Assert.Equal(expected, color);
    }

    /// <summary>Vacío no es un error: es volver al color de AuraStay.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_color_means_the_default(string? input)
    {
        Assert.True(BrandRules.TryNormalizeColor(input, out var color));
        Assert.Null(color);
    }

    /// <summary>
    /// Ni nombres de color ni funciones CSS: el valor acaba dentro de un
    /// atributo <c>style</c>, y solo pasa lo que es seguro poner ahí.
    /// </summary>
    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GGGGGG")]
    [InlineData("rgb(1,2,3)")]
    [InlineData("#000; background:url(x)")]
    public void Anything_that_is_not_a_hex_color_is_rejected(string input)
    {
        Assert.False(BrandRules.TryNormalizeColor(input, out var color));
        Assert.Null(color);
    }

    /// <summary>La plantilla pide el color en tres números separados por comas.</summary>
    [Fact]
    public void The_triplet_matches_the_template_format()
    {
        Assert.Equal("15, 118, 110", BrandRules.RgbTriplet(BrandRules.AuraStayColor));
    }

    /// <summary>
    /// El verde de AuraStay se lee; el amarillo de siempre, no. El contraste
    /// del negro con el blanco es el máximo de la escala, 21.
    /// </summary>
    [Fact]
    public void Contrast_follows_the_wcag_scale()
    {
        Assert.True(BrandRules.IsReadable(BrandRules.AuraStayColor));
        Assert.False(BrandRules.IsReadable("#FFD400"));
        Assert.Equal(21, BrandRules.ContrastWithWhite("#000000"), 3);
        Assert.Equal(1, BrandRules.ContrastWithWhite("#FFFFFF"), 3);
    }

    /// <summary>
    /// La sugerencia es el mismo tono más oscuro, y sí se lee. Un color que
    /// ya se lee no se toca.
    /// </summary>
    [Fact]
    public void The_suggested_shade_is_readable_and_keeps_good_colors()
    {
        var shade = BrandRules.ReadableShade("#FFD400");

        Assert.NotEqual("#FFD400", shade);
        Assert.True(BrandRules.IsReadable(shade));
        Assert.Equal(BrandRules.AuraStayColor, BrandRules.ReadableShade(BrandRules.AuraStayColor));
    }

    /// <summary>
    /// El tipo sale de la firma, no del nombre. Un SVG, aunque diga ser una
    /// imagen, es texto y se rechaza.
    /// </summary>
    [Fact]
    public void Only_png_jpeg_and_webp_signatures_are_images()
    {
        Assert.Equal("image/png", BrandRules.DetectImageType(Png));
        Assert.Equal("image/jpeg", BrandRules.DetectImageType(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0 }));
        Assert.Equal("image/webp", BrandRules.DetectImageType("RIFF\0\0\0\0WEBPVP8 "u8.ToArray()));

        Assert.Null(BrandRules.DetectImageType("<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"u8.ToArray()));
        Assert.Null(BrandRules.DetectImageType("%PDF-1.7"u8.ToArray()));
        Assert.Null(BrandRules.DetectImageType([]));
    }

    /// <summary>La cabecera de un PNG y unos bytes de relleno.</summary>
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 1, 2, 3, 4];
}
