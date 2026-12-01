using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>
/// Las reglas que comparten el mock y el servicio sobre SQL.
/// </summary>
/// <remarks>
/// Probarlas aquí es probar las dos implementaciones a la vez, que es justo
/// para lo que se sacaron a <see cref="LostPropertyRules"/>.
/// </remarks>
public sealed class LostPropertyRulesTests
{
    /// <summary>
    /// El estado sale de las marcas de tiempo, y el cierre manda sobre el aviso.
    /// </summary>
    [Fact]
    public void Status_is_derived_from_timestamps_and_closing_wins()
    {
        var at = DateTime.UtcNow;

        Assert.Equal(PropertyStatus.Found, LostPropertyRules.Status(null, null, null));
        Assert.Equal(PropertyStatus.Notified, LostPropertyRules.Status(at, null, null));
        Assert.Equal(PropertyStatus.Claimed, LostPropertyRules.Status(at, at, null));
        Assert.Equal(PropertyStatus.Disposed, LostPropertyRules.Status(at, null, at));
    }

    /// <summary>
    /// La foto llega en base64 desde el formulario y escapada desde el mock;
    /// las dos se guardan y vuelven intactas.
    /// </summary>
    [Fact]
    public void Photo_round_trips_from_base64_and_from_escaped_svg()
    {
        var bytes = new byte[] { 1, 2, 3, 250 };
        var (type, data) = LostPropertyRules.DecodePhoto($"data:image/png;base64,{Convert.ToBase64String(bytes)}");
        Assert.Equal("image/png", type);
        Assert.Equal(bytes, data);
        Assert.Equal($"data:image/png;base64,{Convert.ToBase64String(bytes)}", LostPropertyRules.EncodePhoto(type, data));

        var (svgType, svg) = LostPropertyRules.DecodePhoto(PropertyOptions.Photos[0]);
        Assert.Equal("image/svg+xml", svgType);
        Assert.StartsWith("<svg", System.Text.Encoding.UTF8.GetString(svg));
    }

    /// <summary>
    /// Un tipo que no es imagen, o una URL que no es <c>data:</c>, no se guarda.
    /// </summary>
    [Theory]
    [InlineData("data:text/html;base64,PGgxPg==")]
    [InlineData("https://example.com/foto.png")]
    [InlineData("data:image/png;base64,@@@")]
    public void Photo_rejects_anything_that_is_not_an_image(string dataUrl) =>
        Assert.Throws<InvalidOperationException>(() => LostPropertyRules.DecodePhoto(dataUrl));

    /// <summary>
    /// Una entrega con un método que no existe no llega a la base, donde el
    /// enum no tendría con qué traducirlo.
    /// </summary>
    [Fact]
    public void Claim_rejects_an_unknown_delivery_method()
    {
        var item = new LostPropertyCard { Code = "OP-0001", Status = PropertyStatus.Found };

        Assert.Throws<InvalidOperationException>(() =>
            LostPropertyRules.NormalizeClaim(item, "Por paloma mensajera", "Ana", "INE", ""));

        var (who, id, _) = LostPropertyRules.NormalizeClaim(item, "Envío por paquetería", " Ana ", " GUIA-1 ", "");
        Assert.Equal("Ana", who);
        Assert.Equal("GUIA-1", id);
    }

    /// <summary>
    /// Las unidades válidas son las que se le pasan, no la lista del mock.
    /// </summary>
    [Fact]
    public void Normalize_validates_against_the_units_it_is_given()
    {
        var draft = new LostPropertyCard { Description = "Cartera", FoundBy = "Ana Torres", Location = "Villa Arena", FoundAt = DateTime.Now.AddHours(-1) };

        Assert.Throws<InvalidOperationException>(() => LostPropertyRules.Normalize(draft, PropertyOptions.Units, DateTime.Now));
        Assert.Equal("Villa Arena", LostPropertyRules.Normalize(draft, ["Villa Arena"], DateTime.Now).Location);
    }

    /// <summary>
    /// Cada etiqueta de la pantalla tiene su valor en la base, y de vuelta.
    /// </summary>
    [Fact]
    public void Every_screen_label_maps_to_the_domain_and_back()
    {
        foreach (var label in PropertyOptions.Categories)
            Assert.Equal(label, LostPropertyRules.Label(LostPropertyRules.Categories[label]));
        foreach (var (label, value) in LostPropertyRules.Channels)
            Assert.Equal(label, LostPropertyRules.Label(value));
        foreach (var (label, value) in LostPropertyRules.DeliveryMethods)
            Assert.Equal(label, LostPropertyRules.Label(value));
    }
}
