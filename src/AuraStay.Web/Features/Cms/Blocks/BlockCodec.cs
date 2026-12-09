using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace AuraStay.Web.Features.Cms.Blocks;

/// <summary>
/// Un tipo de bloque: su clave en <c>cms.Blocks.BlockType</c>, el record que
/// guarda y la versión vigente de ese record.
/// </summary>
public sealed record BlockType(string Key, Type Payload, int Version);

/// <summary>
/// El catálogo de tipos de bloque, compartido por todos los diseños.
/// </summary>
public static class BlockTypes
{
    public static readonly IReadOnlyList<BlockType> All =
    [
        new("hero", typeof(VisualBlockV1), 1),
        new("cta", typeof(VisualBlockV1), 1),
        new("manifesto", typeof(TextBlockV1), 1),
        new("trust_bar", typeof(CardsBlockV1), 1),
        new("highlights", typeof(CardsBlockV1), 1),
        new("offers", typeof(CardsBlockV1), 1),
        new("faq", typeof(FaqBlockV1), 1),
        new("announcement_bar", typeof(AnnouncementBlockV1), 1)
    ];

    public static BlockType? Find(string key) => All.FirstOrDefault(t => t.Key == key);

    public static BlockType Require(string key) =>
        Find(key) ?? throw new InvalidOperationException($"El tipo de bloque «{key}» no existe en el catálogo.");
}

/// <summary>
/// Convierte el contenido de un bloque entre su record y el JSON de la base.
/// </summary>
public static class BlockCodec
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static string Write(string blockType, IBlockPayload payload)
    {
        var type = BlockTypes.Require(blockType);
        if (payload.GetType() != type.Payload)
            throw new InvalidOperationException($"El bloque «{blockType}» guarda {type.Payload.Name}, no {payload.GetType().Name}.");
        return JsonSerializer.Serialize(payload, type.Payload, Json);
    }

    public static IBlockPayload Read(string blockType, int schemaVersion, string json)
    {
        var type = BlockTypes.Require(blockType);
        if (schemaVersion < 1 || schemaVersion > type.Version)
            throw new InvalidOperationException($"El bloque «{blockType}» no conoce la versión {schemaVersion} de su contenido.");

        try
        {
            return (IBlockPayload?)JsonSerializer.Deserialize(json, type.Payload, Json)
                ?? throw new InvalidOperationException($"El contenido del bloque «{blockType}» está vacío.");
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"El contenido del bloque «{blockType}» no tiene la forma de su tipo.", ex);
        }
    }
}
