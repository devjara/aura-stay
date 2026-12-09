using System.Text.Json;

namespace AuraStay.Web.Features.Cms.Sections.Models;

public sealed record SectionPage(string Slug, string Name);
public sealed record SectionKind(string Key, string Name, string Description, string Icon);
public sealed record MediaChoice(string Id, string Name, string Url, string Alt, string Size);

public static class SectionCatalog
{
    public static readonly IReadOnlyList<SectionPage> Pages =
    [new("home", "Inicio"), new("suites", "Unidades"), new("dining", "Gastronomía"),
     new("experiences", "Experiencias"), new("romance", "Romance y Eventos"), new("concierge", "Concierge")];

    public static readonly IReadOnlyList<SectionKind> Kinds =
    [
        new("hero", "Portada principal", "Imagen de portada, titular y botón principal.", "ri-image-2-line"),
        new("manifesto", "Manifiesto / Intro", "Una presentación breve de tu alojamiento.", "ri-text"),
        new("trust_bar", "Franja de beneficios", "Beneficios y motivos para reservar.", "ri-shield-check-line"),
        new("highlights", "Puntos destacados", "Tarjetas de servicios y experiencias.", "ri-layout-grid-line"),
        new("offers", "Ofertas / Privilegios", "Tarjetas con propuestas y beneficios.", "ri-price-tag-3-line"),
        new("faq", "Preguntas frecuentes", "Preguntas y respuestas ordenables.", "ri-question-answer-line"),
        new("announcement_bar", "Franja de temporada", "Un aviso con vigencia y enlace opcionales.", "ri-megaphone-line"),
        new("cta", "Cierre CTA", "Imagen y botón para invitar a reservar o contactar.", "ri-cursor-line")
    ];

    public static readonly IReadOnlyList<MediaChoice> Media =
    [
        new("resort", "Alojamiento entre naturaleza", "/assets/images/aurastay/auth-resort.webp", "Vista del alojamiento y sus áreas exteriores", "WebP · 1600 × 1000"),
        new("suite", "Unidad con terraza", "/assets/images/aurastay/cms-suite.svg", "Ilustración de una unidad con terraza privada", "SVG · 1200 × 720"),
        new("dining", "Mesa de temporada", "/assets/images/aurastay/cms-dining.svg", "Ilustración de una mesa preparada para dos personas", "SVG · 1200 × 720"),
        new("experience", "Naturaleza y descanso", "/assets/images/aurastay/cms-experience.svg", "Ilustración de un paisaje con sendero y montañas", "SVG · 1200 × 720"),
        new("concierge", "Atención a tu llegada", "/assets/images/aurastay/cms-concierge.svg", "Ilustración de un espacio de bienvenida", "SVG · 1200 × 720"),
        new("season", "Una pausa frente al agua", "/assets/images/aurastay/cms-season.svg", "Ilustración de una terraza junto al agua al atardecer", "SVG · 1200 × 720")
    ];

    public static SectionKind Kind(string key) => Kinds.FirstOrDefault(k => key == k.Key || key.StartsWith(k.Key + "_", StringComparison.Ordinal)) ?? Kinds[1];
    public static string PageName(string slug) => Pages.FirstOrDefault(p => p.Slug == slug)?.Name ?? slug;
    public static bool IsCards(string key) => Kind(key).Key is "trust_bar" or "highlights" or "offers";
    public static bool IsVisual(string key) => Kind(key).Key is "hero" or "cta";
    public static bool IsKnownKey(string key) => Kinds.Any(k => key == k.Key ||
        (key.StartsWith(k.Key + "_", StringComparison.Ordinal) && int.TryParse(key[(k.Key.Length + 1)..], out var suffix) && suffix >= 2));
}

public sealed class SectionItem
{
    public string Label { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public string Link { get; set; } = "";
}

public sealed class SectionContent
{
    public string PanelName { get; set; } = "";
    public string Eyebrow { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Description { get; set; } = "";
    public string ButtonText { get; set; } = "";
    public string Link { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public string ImageAlt { get; set; } = "";
    public DateOnly? StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public List<SectionItem> Items { get; set; } = [];
    public SectionContent Copy() => JsonSerializer.Deserialize<SectionContent>(JsonSerializer.Serialize(this))!;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasText => !string.IsNullOrWhiteSpace(Headline) || !string.IsNullOrWhiteSpace(Description) || Items.Any(i => !string.IsNullOrWhiteSpace(i.Title));

    public SectionContent Structure() => new()
    {
        PanelName = PanelName, ImageUrl = ImageUrl, Link = Link, StartsOn = StartsOn, EndsOn = EndsOn,
        Items = Items.Select(i => new SectionItem { ImageUrl = i.ImageUrl, Link = i.Link }).ToList()
    };
}

public sealed class SectionTranslation
{
    public string LanguageCode { get; set; } = "es";
    public SectionContent Content { get; set; } = new();
    public bool IsPublished { get; set; }
    public string ContentJson => JsonSerializer.Serialize(Content, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    public SectionTranslation Copy() => new() { LanguageCode = LanguageCode, Content = Content.Copy(), IsPublished = IsPublished };
}

public sealed class SectionBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string PageSlug { get; set; } = "home";
    public string SectionKey { get; set; } = "hero";
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string UpdatedBy { get; set; } = "Administración";
    public Dictionary<string, SectionTranslation> Translations { get; set; } = [];
    public bool IsProtected => PageSlug == "home" && SectionKey == "hero";
    public SectionTranslation? Translation(string language) => Translations.GetValueOrDefault(language);
    public bool IsComplete(string language) => Translation(language) is { } translation && SectionRules.Validate(SectionKey, translation.Content, true).Count == 0;
    public SectionBlock Copy() => new()
    {
        Id = Id, PageSlug = PageSlug, SectionKey = SectionKey, Name = Name, SortOrder = SortOrder,
        UpdatedAt = UpdatedAt, UpdatedBy = UpdatedBy, Translations = Translations.ToDictionary(p => p.Key, p => p.Value.Copy())
    };
}

public sealed record SectionFilter(string Search = "", string Page = "", string Language = "es", string State = "")
{
    public bool Matches(SectionBlock block)
    {
        var language = Language == "missing" ? "es" : Language;
        var translation = block.Translation(language);
        return (Page.Length == 0 || block.PageSlug == Page)
            && (Language != "missing" || !block.IsComplete("en"))
            && (State.Length == 0 || (State == "published" ? translation?.IsPublished == true : translation?.IsPublished != true))
            && (Search.Length == 0 || $"{block.Name} {block.SectionKey} {translation?.Content.Headline}".Contains(Search, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed record SectionKpis(int Total, int Published, int SpanishCoverage, int EnglishCoverage, DateTime UpdatedAt, string UpdatedBy);
public sealed record SectionCreateRequest(string PageSlug, string Kind, string Name, string Language, bool Publish);
public sealed record SectionSaveRequest(SectionBlock Draft, string Language, bool Publish);
public sealed record SectionEditRequest(Guid Id, string Language);
public sealed record SectionResult(bool Ok, string Message, SectionBlock? Block = null);

public static class SectionRules
{
    public static bool IsSafeLink(string? link) => string.IsNullOrWhiteSpace(link)
        || (!link.Any(char.IsControl) && !link.Contains('\\') &&
            ((link.StartsWith('/') && !link.StartsWith("//", StringComparison.Ordinal)) || link.StartsWith('#')
            || (Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")));

    public static IReadOnlyList<string> Validate(string key, SectionContent content, bool publish)
    {
        var errors = new List<string>();
        if (!SectionCatalog.IsKnownKey(key)) errors.Add("Selecciona un tipo de bloque compatible con la plantilla.");
        if (content.Eyebrow.Length > 40 || content.Headline.Length > 70 || content.Description.Length > 220)
            errors.Add("Respeta los límites de 40, 70 y 220 caracteres de los textos principales.");
        if (content.ButtonText.Length > 40 || content.ImageAlt.Length > 160)
            errors.Add("El botón admite 40 caracteres y el texto alternativo 160.");
        if (!IsSafeLink(content.Link) || content.Items.Any(i => !IsSafeLink(i.Link)))
            errors.Add("Usa un enlace interno, un ancla o una URL http/https válida.");
        if (content.ImageUrl.Length > 0 && !SectionCatalog.Media.Any(m => m.Url == content.ImageUrl)
            || content.Items.Any(i => i.ImageUrl.Length > 0 && !SectionCatalog.Media.Any(m => m.Url == i.ImageUrl)))
            errors.Add("Elige imágenes de la biblioteca disponible.");
        if (content.StartsOn is { } start && content.EndsOn is { } end && end < start)
            errors.Add("La vigencia final debe ser igual o posterior a la inicial.");
        if (content.Items.Count > 8 || content.Items.Any(i => i.Label.Length > 40 || i.Title.Length > 100 || i.Description.Length > 400))
            errors.Add("Usa hasta 8 ítems, con etiqueta de 40, título de 100 y descripción de 400 caracteres.");
        if (publish)
        {
            if (string.IsNullOrWhiteSpace(content.Headline)) errors.Add("Escribe el titular antes de publicar.");
            if (SectionCatalog.IsVisual(key) && (string.IsNullOrWhiteSpace(content.ButtonText) || string.IsNullOrWhiteSpace(content.Link)))
                errors.Add("Completa el texto y el destino del botón antes de publicar.");
            if (content.ImageUrl.Length > 0 && string.IsNullOrWhiteSpace(content.ImageAlt)) errors.Add("Describe la imagen en el texto alternativo antes de publicar.");
            if ((SectionCatalog.IsCards(key) || SectionCatalog.Kind(key).Key == "faq")
                && (content.Items.Count == 0 || content.Items.Any(i => string.IsNullOrWhiteSpace(i.Title) || string.IsNullOrWhiteSpace(i.Description))))
                errors.Add("Completa los títulos y descripciones de cada ítem antes de publicar.");
        }
        return errors;
    }
}
