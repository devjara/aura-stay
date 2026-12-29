using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>
/// Las reglas de la carta que no dependen de la base: validación y nombres.
/// </summary>
public static class MenuRules
{
    /// <summary>El primer motivo por el que un centro no se puede guardar, o <c>null</c>.</summary>
    public static string? ValidateVenue(Venue venue)
    {
        if (string.IsNullOrWhiteSpace(venue.Name))
            return "El restaurante necesita un nombre.";

        if (venue.MaxCapacityPerSlot < 1)
            return "La capacidad por turno tiene que ser de al menos un comensal.";

        if (venue.Schedules.Count == 0)
            return "Añade al menos un turno con su horario.";

        if (venue.Schedules.Any(s => s.Service.Id == Guid.Empty))
            return "Elige el servicio de cada turno.";

        if (venue.Schedules.FirstOrDefault(s => !s.IsValid) is { } broken)
            return $"En el turno de {broken.Service.Name.ToLowerInvariant()}, la hora de cierre tiene que ser posterior a la de apertura.";

        if (venue.Schedules.FirstOrDefault(s => s.Days.Count == 0) is { } dayless)
            return $"El turno de {dayless.Service.Name.ToLowerInvariant()} no tiene ningún día marcado.";

        var repeated = venue.Schedules.GroupBy(s => s.Service.Id).FirstOrDefault(g => g.Count() > 1);

        if (repeated is not null)
            return $"Hay dos turnos de {repeated.First().Service.Name.ToLowerInvariant()}. Junta sus días en uno solo.";

        return null;
    }

    /// <summary>El primer motivo por el que un platillo no se puede guardar, o <c>null</c>.</summary>
    public static string? ValidateDish(Dish dish)
    {
        if (string.IsNullOrWhiteSpace(dish.Name))
            return "El platillo necesita un nombre.";

        if (dish.Price < 0m)
            return "El precio no puede ser negativo.";

        if (dish.Category.Id == Guid.Empty)
            return "Elige una categoría de la carta.";

        return null;
    }

    /// <summary>Lo que mide como máximo una etiqueta escrita a mano.</summary>
    public const int MaxCustomTagLength = 30;

    /// <summary>Cuántas etiquetas propias caben en un platillo.</summary>
    public const int MaxCustomTags = 6;

    /// <summary>La foto más grande que se acepta, ya reducida por el navegador: 5 MB.</summary>
    public const int MaxPhotoBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Limpia las etiquetas escritas a mano. La que coincide con una de siempre pasa a ser esa, para que cruce con las alergias de la mesa.
    /// </summary>
    public static (IReadOnlyList<DietTag> Tags, IReadOnlyList<string> Custom) NormalizeTags(IEnumerable<DietTag> tags, IEnumerable<string> custom)
    {
        var known = tags.ToHashSet();
        var labels = new List<string>();

        foreach (var raw in custom)
        {
            var label = string.Join(' ', (InputSanitizer.Text(raw, MaxCustomTagLength) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (label.Length == 0) continue;

            var match = DietTagText.All.Where(t => Same(t.Label(), label)).ToList();
            if (match.Count > 0) known.Add(match[0]);
            else if (!labels.Any(l => Same(l, label))) labels.Add(label);
        }

        return ([.. DietTagText.All.Where(known.Contains)], labels);
    }

    private static bool Same(string a, string b) =>
        string.Compare(a, b, new System.Globalization.CultureInfo("es-MX"),
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) == 0;

    /// <summary>Si los bytes empiezan con la firma de un PDF, <c>%PDF-</c>.</summary>
    public static bool IsPdf(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 5 && bytes[..5].SequenceEqual("%PDF-"u8);

    /// <summary>
    /// El nombre con que se guarda y se descarga: sin ruta, sin caracteres que
    /// rompan la cabecera de descarga, con extensión .pdf y de 200 como máximo.
    /// </summary>
    public static string SafePdfName(string? fileName)
    {
        var name = (fileName ?? "").Split('/', '\\')[^1];
        name = new string([.. name.Where(c => !char.IsControl(c) && c is not ('"' or '\\' or '/' or ';'))]).Trim();

        if (name.Length == 0)
            name = "carta.pdf";

        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            name += ".pdf";

        return name.Length <= 200 ? name : name[..196] + ".pdf";
    }

    /// <summary>«Pulpo a la brasa (copia 2)» si «(copia)» ya existe.</summary>
    public static string NextCopyName(string original, IEnumerable<string> siblings)
    {
        var taken = siblings.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidate = $"{original} (copia)";
        var n = 2;

        while (taken.Contains(candidate))
            candidate = $"{original} (copia {n++})";

        return candidate;
    }
}
