using AuraStay.Web.Features.Cms.Blocks;
using AuraStay.Web.Features.Cms.Sections.Models;
using AuraStay.Web.Features.Cms.Sections.Services;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// Los tipos de bloque y su JSON: lo que se guarda, lo que se lee y lo que se rechaza.
/// </summary>
public sealed class BlockCodecTests
{
    private static readonly Guid Image = Guid.Parse("0193e7a1-0000-7000-8000-000000000001");
    private const string ImageUrl = "/media/0193e7a1";

    /// <summary>
    /// Un tipo nuevo en el editor sin record donde guardarse no llegaría a la base.
    /// </summary>
    [Fact]
    public void Every_editor_kind_has_a_stored_block_type()
    {
        Assert.All(SectionCatalog.Kinds, kind => Assert.NotNull(BlockTypes.Find(kind.Key)));
    }

    /// <summary>
    /// Lo que se escribe en el editor sobrevive al viaje a JSON y de vuelta,
    /// campo por campo, en cada forma de bloque.
    /// </summary>
    [Theory]
    [InlineData("hero")]
    [InlineData("manifesto")]
    [InlineData("offers")]
    [InlineData("faq")]
    [InlineData("announcement_bar")]
    public void Content_survives_the_round_trip_through_json(string blockType)
    {
        var content = Sample(blockType);

        var json = BlockCodec.Write(blockType, SectionContentMapping.ToPayload(blockType, content, _ => Image));
        var back = SectionContentMapping.ToContent(BlockCodec.Read(blockType, 1, json), _ => ImageUrl);

        Assert.Equivalent(content, back, strict: true);
    }

    /// <summary>
    /// Cada tipo guarda solo sus campos: una portada no arrastra tarjetas ni
    /// unas preguntas frecuentes, imágenes.
    /// </summary>
    [Fact]
    public void Each_type_stores_only_its_own_fields()
    {
        var hero = BlockCodec.Write("hero", SectionContentMapping.ToPayload("hero", Sample("hero"), _ => Image));
        var faq = BlockCodec.Write("faq", SectionContentMapping.ToPayload("faq", Sample("faq"), _ => Image));

        Assert.DoesNotContain("items", hero);
        Assert.DoesNotContain("startsOn", hero);
        Assert.DoesNotContain("imageId", faq);
        Assert.Contains("\"question\"", faq);
    }

    /// <summary>
    /// Las imágenes se guardan por id de la biblioteca y salen como referencias,
    /// sin repetirse.
    /// </summary>
    [Fact]
    public void Images_are_stored_by_id_and_listed_as_references()
    {
        var content = Sample("offers");
        content.Items.Add(new SectionItem { Title = "Otra", Description = "Con la misma imagen", ImageUrl = ImageUrl });

        var payload = SectionContentMapping.ToPayload("offers", content, _ => Image);

        Assert.Equal([Image], payload.MediaIds());
        Assert.DoesNotContain(ImageUrl, BlockCodec.Write("offers", payload));
    }

    /// <summary>
    /// Un contenido de una versión que este código no conoce, o al que le falta
    /// un campo, se rechaza en lugar de pintarse a medias.
    /// </summary>
    [Fact]
    public void Unknown_versions_and_incomplete_json_are_rejected()
    {
        var json = BlockCodec.Write("manifesto", new TextBlockV1("Eyebrow", "Titular", "Texto"));

        Assert.Throws<InvalidOperationException>(() => BlockCodec.Read("manifesto", 2, json));
        Assert.Throws<InvalidOperationException>(() => BlockCodec.Read("manifesto", 1, """{"eyebrow":"","headline":""}"""));
        Assert.Throws<InvalidOperationException>(() => BlockCodec.Read("desconocido", 1, json));
        Assert.Throws<InvalidOperationException>(() => BlockCodec.Write("hero", new TextBlockV1("", "", "")));
    }

    /// <summary>
    /// Los precios nunca van en el contenido: el sitio los pide al motor de tarifas.
    /// </summary>
    [Fact]
    public void No_block_type_stores_a_price()
    {
        string[] forbidden = ["Price", "Rate", "Amount", "Total", "Cost"];
        var types = BlockTypes.All.Select(t => t.Payload).Concat([typeof(CardV1), typeof(FaqEntryV1)]).Distinct();

        Assert.All(types.SelectMany(t => t.GetProperties()), property =>
            Assert.DoesNotContain(forbidden, word => property.Name.Contains(word, StringComparison.Ordinal)));
    }

    private static SectionContent Sample(string blockType) => blockType switch
    {
        "hero" => new SectionContent
        {
            Eyebrow = "Tu pausa", Headline = "Bienvenida", Description = "Texto", ButtonText = "Reservar",
            Link = "/reservar", ImageUrl = ImageUrl, ImageAlt = "Vista del alojamiento"
        },
        "manifesto" => new SectionContent { Eyebrow = "Esencia", Headline = "Nuestra casa", Description = "Texto" },
        "offers" => new SectionContent
        {
            Eyebrow = "Ofertas", Headline = "Privilegios", Description = "Texto",
            Items = [new SectionItem { Label = "01", Title = "Desayuno", Description = "Incluido", ImageUrl = ImageUrl, Link = "/ofertas" }]
        },
        "faq" => new SectionContent
        {
            Eyebrow = "Dudas", Headline = "Antes de llegar", Description = "Texto",
            Items = [new SectionItem { Title = "¿A qué hora llego?", Description = "Desde las 15:00." }]
        },
        "announcement_bar" => new SectionContent
        {
            Headline = "Temporada de invierno", Description = "Texto", ButtonText = "Ver", Link = "/temporada",
            StartsOn = new DateOnly(2026, 12, 1), EndsOn = new DateOnly(2027, 1, 6)
        },
        _ => throw new ArgumentOutOfRangeException(nameof(blockType))
    };
}
