namespace AuraStay.Web.Features.Cms.Blocks;

/// <summary>
/// El contenido de un bloque en un idioma, tal como se guarda en
/// <c>cms.BlockContents</c>. Solo lleva los campos de su tipo.
/// </summary>
public interface IBlockPayload
{
    /// <summary>Las imágenes de la biblioteca que usa, para <c>cms.BlockReferences</c>.</summary>
    IEnumerable<Guid> MediaIds();
}

/// <summary>Portada o cierre: imagen de fondo, titular y un botón.</summary>
public sealed record VisualBlockV1(
    string Eyebrow,
    string Headline,
    string Description,
    string ButtonText,
    string Link,
    Guid? ImageId,
    string ImageAlt) : IBlockPayload
{
    public IEnumerable<Guid> MediaIds() => ImageId is { } id ? [id] : [];
}

/// <summary>Un texto breve de presentación.</summary>
public sealed record TextBlockV1(string Eyebrow, string Headline, string Description) : IBlockPayload
{
    public IEnumerable<Guid> MediaIds() => [];
}

/// <summary>Una tarjeta de beneficios, destacados u ofertas.</summary>
public sealed record CardV1(string Label, string Title, string Description, Guid? ImageId, string Link);

/// <summary>Un encabezado con tarjetas ordenadas.</summary>
public sealed record CardsBlockV1(string Eyebrow, string Headline, string Description, IReadOnlyList<CardV1> Cards) : IBlockPayload
{
    public IEnumerable<Guid> MediaIds() => Cards.Where(c => c.ImageId is not null).Select(c => c.ImageId!.Value).Distinct();
}

/// <summary>Una pregunta frecuente con su respuesta.</summary>
public sealed record FaqEntryV1(string Question, string Answer);

/// <summary>Un encabezado con preguntas frecuentes ordenadas.</summary>
public sealed record FaqBlockV1(string Eyebrow, string Headline, string Description, IReadOnlyList<FaqEntryV1> Entries) : IBlockPayload
{
    public IEnumerable<Guid> MediaIds() => [];
}

/// <summary>Un aviso de temporada con vigencia y enlace opcionales.</summary>
public sealed record AnnouncementBlockV1(
    string Message,
    string Description,
    string LinkText,
    string Link,
    DateOnly? StartsOn,
    DateOnly? EndsOn) : IBlockPayload
{
    public IEnumerable<Guid> MediaIds() => [];
}
