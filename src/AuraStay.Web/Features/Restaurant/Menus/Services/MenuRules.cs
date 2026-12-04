using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>
/// Las reglas de la carta que no dependen de la base: validación y nombres.
/// </summary>
/// <remarks>
/// Son las de <c>MenuMockService</c>, sacadas a funciones puras para que el
/// servicio SQL las aplique antes de escribir y las pruebas las usen sin base.
/// </remarks>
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

        if (venue.Schedules.FirstOrDefault(s => !s.IsValid) is { } broken)
            return $"En el turno de {broken.Period.Label().ToLowerInvariant()}, la hora de cierre tiene que ser posterior a la de apertura.";

        if (venue.Schedules.FirstOrDefault(s => s.Days.Count == 0) is { } dayless)
            return $"El turno de {dayless.Period.Label().ToLowerInvariant()} no tiene ningún día marcado.";

        // Dos turnos del mismo periodo se pisarían en la tabla y en la carta:
        // el huésped vería dos horarios de cena sin saber cuál vale.
        var repeated = venue.Schedules.GroupBy(s => s.Period).FirstOrDefault(g => g.Count() > 1);

        if (repeated is not null)
            return $"Hay dos turnos de {repeated.Key.Label().ToLowerInvariant()}. Junta sus días en uno solo.";

        return null;
    }

    /// <summary>El primer motivo por el que un platillo no se puede guardar, o <c>null</c>.</summary>
    public static string? ValidateDish(Dish dish)
    {
        if (string.IsNullOrWhiteSpace(dish.Name))
            return "El platillo necesita un nombre.";

        if (dish.Price < 0m)
            return "El precio no puede ser negativo.";

        if (!Enum.IsDefined(dish.Category))
            return "Elige una categoría de la carta.";

        return null;
    }

    /// <summary>Si los bytes empiezan con la firma de un PDF, <c>%PDF-</c>.</summary>
    public static bool IsPdf(ReadOnlySpan<byte> bytes) =>
        bytes.Length > 5 && bytes[..5].SequenceEqual("%PDF-"u8);

    /// <summary>
    /// El nombre con que se guarda y se descarga: sin ruta, sin caracteres que
    /// rompan la cabecera de descarga, con extensión .pdf y de 200 como máximo.
    /// </summary>
    public static string SafePdfName(string? fileName)
    {
        // Las dos barras y no Path.GetFileName: en Linux «\» no es separador, y
        // el nombre llega del navegador de alguien con Windows.
        var name = (fileName ?? "").Split('/', '\\')[^1];
        name = new string([.. name.Where(c => !char.IsControl(c) && c is not ('"' or '\\' or '/' or ';'))]).Trim();

        if (name.Length == 0)
            name = "carta.pdf";

        if (!name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            name += ".pdf";

        return name.Length <= 200 ? name : name[..196] + ".pdf";
    }

    /// <summary>«Pulpo a la brasa (copia 2)» si «(copia)» ya existe.</summary>
    /// <remarks>
    /// Sin esto, duplicar dos veces chocaría contra el nombre repetido y el
    /// segundo clic parecería no hacer nada.
    /// </remarks>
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
