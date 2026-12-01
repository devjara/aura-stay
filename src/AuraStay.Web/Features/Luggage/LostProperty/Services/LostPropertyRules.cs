using System.Text;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Luggage.LostProperty.Models;

namespace AuraStay.Web.Features.Luggage.LostProperty.Services;

/// <summary>
/// Las reglas del mostrador de objetos perdidos, en un solo sitio.
/// </summary>
/// <remarks>
/// <para>
/// <b>Existe para no repetir lo que pasó en el guardaequipaje.</b> Allí las
/// reglas quedaron escritas dos veces —en el mock y en el servicio sobre SQL—
/// y las pruebas, que ejercitan el mock, dejaron de cubrir el código que se
/// ejecuta (apartado 34 de la bitácora). Aquí el mock y
/// <see cref="LostPropertyService"/> llaman a estas mismas funciones, así que
/// las pruebas del mock prueban también la regla real.
/// </para>
/// <para>
/// Todo es puro: recibe el borrador o el objeto y devuelve el valor saneado, o
/// lanza <see cref="InvalidOperationException"/> con el texto que la pantalla
/// enseña tal cual.
/// </para>
/// </remarks>
public static class LostPropertyRules
{
    /// <summary>Los plazos de resguardo que ofrece el formulario.</summary>
    public static readonly int[] RetentionOptions = [30, 60, 90];

    /// <summary>Dónde va todo objeto de alto valor, sin discusión.</summary>
    public const string SafeStorage = "Caja Fuerte";

    /// <summary>Lo que pesa como máximo una foto ya decodificada.</summary>
    public const int MaxPhotoBytes = 5 * 1024 * 1024;

    private static readonly string[] PhotoTypes = ["image/jpeg", "image/png", "image/webp", "image/svg+xml"];

    // ─────────────────────── etiquetas ↔ dominio ───────────────────────
    //
    // La pantalla habla con etiquetas en castellano y la base con enums que se
    // guardan en snake_case. La traducción vive aquí para que el mock y el
    // servicio no puedan discrepar sobre qué significa «Correo».

    public static readonly IReadOnlyDictionary<string, LostItemCategory> Categories =
        new Dictionary<string, LostItemCategory>
        {
            ["Electrónica"] = LostItemCategory.Electronics,
            ["Documentos / Valor"] = LostItemCategory.Documents,
            ["Ropa y Accesorios"] = LostItemCategory.Clothing,
            ["Joyería"] = LostItemCategory.Jewelry,
            ["Otros"] = LostItemCategory.Other
        };

    public static readonly IReadOnlyDictionary<string, NotifyChannel> Channels =
        new Dictionary<string, NotifyChannel>
        {
            ["Correo"] = NotifyChannel.Email,
            ["WhatsApp (n8n)"] = NotifyChannel.WhatsApp
        };

    public static readonly IReadOnlyDictionary<string, LostItemDelivery> DeliveryMethods =
        new Dictionary<string, LostItemDelivery>
        {
            ["Entrega presencial en recepción"] = LostItemDelivery.InPerson,
            ["Envío por paquetería"] = LostItemDelivery.Courier
        };

    public static string Label(LostItemCategory value) => Categories.First(x => x.Value == value).Key;
    public static string Label(NotifyChannel value) => Channels.First(x => x.Value == value).Key;
    public static string Label(LostItemDelivery value) => DeliveryMethods.First(x => x.Value == value).Key;

    // ─────────────────────────── registro ───────────────────────────

    /// <summary>
    /// Valida y sanea un hallazgo antes de guardarlo.
    /// </summary>
    /// <param name="units">
    /// Las unidades válidas. El mock pasa su lista fija; el servicio, las de
    /// <c>core.Units</c>. Por eso no se lee de <see cref="PropertyOptions"/>.
    /// </param>
    public static LostPropertyCard Normalize(LostPropertyCard draft, IReadOnlyCollection<string> units, DateTime now)
    {
        var clean = draft with
        {
            Description = InputSanitizer.Text(draft.Description, 120)?.Trim() ?? "",
            FoundBy = InputSanitizer.PersonName(draft.FoundBy, 80)?.Trim() ?? "",
            Storage = InputSanitizer.Text(draft.Storage, 120)?.Trim() ?? ""
        };

        if (string.IsNullOrWhiteSpace(clean.Description) || string.IsNullOrWhiteSpace(clean.FoundBy) || string.IsNullOrWhiteSpace(clean.Storage))
            throw new InvalidOperationException("Completa descripción, personal y ubicación de almacén.");

        var places = clean.CommonArea ? PropertyOptions.Areas : units;
        if (!Categories.ContainsKey(clean.Category) || !RetentionOptions.Contains(clean.RetentionDays) || !places.Contains(clean.Location))
            throw new InvalidOperationException("Selecciona una categoría, lugar y plazo de resguardo válidos.");

        if (clean.FoundAt > now.AddMinutes(1))
            throw new InvalidOperationException("La fecha del hallazgo no puede estar en el futuro.");

        // Un área común también admite huésped: unas gafas olvidadas en el
        // Beach Club tienen dueño si alguien lo identifica.
        if (clean.HighValue)
            clean.Storage = SafeStorage;

        return clean;
    }

    // ──────────────────────────── acciones ────────────────────────────

    /// <summary>Valida un aviso y devuelve el mensaje saneado.</summary>
    public static string NormalizeNotice(LostPropertyCard item, string channel, string message)
    {
        var clean = InputSanitizer.MultilineText(message, 2000)?.Trim() ?? "";

        if (!Channels.ContainsKey(channel))
            throw new InvalidOperationException("Selecciona un canal de aviso válido.");

        var contact = channel == "Correo" ? item.Email : item.Phone;
        if (!item.Pending || string.IsNullOrWhiteSpace(item.GuestName) || string.IsNullOrWhiteSpace(clean) || string.IsNullOrWhiteSpace(contact))
            throw new InvalidOperationException("Vincula un huésped con datos de contacto y escribe el mensaje antes de notificar.");

        return clean;
    }

    /// <summary>Valida una entrega y devuelve los tres textos saneados.</summary>
    public static (string Receiver, string Identification, string Notes) NormalizeClaim(
        LostPropertyCard item, string method, string receiver, string identification, string notes)
    {
        var who = InputSanitizer.PersonName(receiver, 100)?.Trim() ?? "";
        var id = InputSanitizer.Text(identification, 100)?.Trim() ?? "";
        var note = InputSanitizer.MultilineText(notes, 1000)?.Trim() ?? "";

        if (!item.Pending || string.IsNullOrWhiteSpace(who) || string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("Indica quién recibe y su identificación o número de guía.");

        if (!DeliveryMethods.ContainsKey(method))
            throw new InvalidOperationException("Selecciona cómo se entrega el objeto.");

        return (who, id, note);
    }

    /// <summary>Valida el cierre por vencimiento y devuelve el motivo saneado.</summary>
    public static string NormalizeDisposal(LostPropertyCard item, string reason, DateTime now)
    {
        var clean = InputSanitizer.MultilineText(reason, 1000)?.Trim() ?? "";

        if (!item.Pending || item.Deadline > now || string.IsNullOrWhiteSpace(clean))
            throw new InvalidOperationException("Solo puedes cerrar un resguardo vencido e indicando el motivo.");

        return clean;
    }

    // ──────────────────────────── estado ────────────────────────────

    /// <summary>
    /// El estado se deduce de qué marcas de tiempo hay, no se guarda.
    /// </summary>
    /// <remarks>
    /// Mismo criterio que el folio del guardaequipaje: una columna de estado
    /// que dijera «Notificado» con <c>ClaimedAtUtc</c> lleno sería un objeto
    /// entregado que la bandeja sigue contando como pendiente.
    /// </remarks>
    public static PropertyStatus Status(DateTime? notifiedAtUtc, DateTime? claimedAtUtc, DateTime? disposedAtUtc) =>
        disposedAtUtc.HasValue ? PropertyStatus.Disposed
        : claimedAtUtc.HasValue ? PropertyStatus.Claimed
        : notifiedAtUtc.HasValue ? PropertyStatus.Notified
        : PropertyStatus.Found;

    // ──────────────────────────── foto ────────────────────────────

    /// <summary>
    /// Separa una URL <c>data:</c> en tipo y bytes.
    /// </summary>
    /// <remarks>
    /// Acepta las dos formas que llegan: base64, que es lo que produce la
    /// carga de imágenes del formulario, y texto escapado, que es como vienen
    /// los SVG de muestra del mock.
    /// </remarks>
    public static (string ContentType, byte[] Data) DecodePhoto(string dataUrl)
    {
        const string prefix = "data:";
        var comma = dataUrl.IndexOf(',');

        if (!dataUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || comma < 0)
            throw new InvalidOperationException("La foto no tiene un formato válido.");

        var header = dataUrl[prefix.Length..comma];
        var isBase64 = header.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
        var type = (isBase64 ? header[..^";base64".Length] : header).Split(';')[0].Trim().ToLowerInvariant();

        if (!PhotoTypes.Contains(type))
            throw new InvalidOperationException("Selecciona una imagen JPG, PNG o WebP.");

        byte[] data;
        try
        {
            var payload = dataUrl[(comma + 1)..];
            data = isBase64 ? Convert.FromBase64String(payload) : Encoding.UTF8.GetBytes(Uri.UnescapeDataString(payload));
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("La foto no tiene un formato válido.");
        }

        if (data.Length == 0 || data.Length > MaxPhotoBytes)
            throw new InvalidOperationException("La foto debe pesar como máximo 5 MB.");

        return (type, data);
    }

    /// <summary>La foto guardada, otra vez como URL <c>data:</c> para la etiqueta <c>img</c>.</summary>
    public static string EncodePhoto(string contentType, byte[] data) =>
        $"data:{contentType};base64,{Convert.ToBase64String(data)}";
}
