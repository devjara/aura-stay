using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>
/// Cruza las alergias de una silla con las etiquetas de un platillo. No se
/// guarda: se calcula al pintar, así que corregir la carta corrige los avisos.
/// </summary>
public static class DietClash
{
    /// <summary>
    /// Las banderas con las que choca el platillo. Sin etiquetas conocidas
    /// (platillo borrado de la carta) no se avisa nada: no se sabe qué lleva.
    /// </summary>
    public static IReadOnlyList<DietFlag> Find(IEnumerable<DietFlag> flags, IReadOnlyCollection<DietTag>? tags)
    {
        if (tags is null) return [];

        return [.. flags.Distinct().Where(flag => Clashes(flag, tags)).OrderBy(f => f)];
    }

    /// <summary>Las banderas de una silla: las suyas y las de toda la mesa (silla 0).</summary>
    public static IReadOnlyList<DietFlag> ForSeat(IReadOnlyDictionary<int, IReadOnlyList<DietFlag>> flags, int seat) =>
        [.. flags.GetValueOrDefault(seat, []).Concat(flags.GetValueOrDefault(0, [])).Distinct().OrderBy(f => f)];

    public static bool Clashes(DietFlag flag, IReadOnlyCollection<DietTag> tags) => flag switch
    {
        DietFlag.Nuts => tags.Contains(DietTag.ContainsNuts),
        DietFlag.Shellfish => tags.Contains(DietTag.Shellfish),
        DietFlag.Gluten => !tags.Contains(DietTag.GlutenFree),
        DietFlag.Lactose => !tags.Contains(DietTag.LactoseFree),
        DietFlag.Vegetarian => !tags.Contains(DietTag.Vegetarian) && !tags.Contains(DietTag.Vegan),
        DietFlag.Vegan => !tags.Contains(DietTag.Vegan),
        _ => false
    };

    /// <summary>Cómo se llama cada bandera en pantalla, igual que en la maqueta.</summary>
    public static string Label(DietFlag flag) => flag switch
    {
        DietFlag.Nuts => "Frutos secos",
        DietFlag.Shellfish => "Mariscos",
        DietFlag.Gluten => "Celiaco",
        DietFlag.Lactose => "Lactosa",
        DietFlag.Vegetarian => "Vegetariano",
        DietFlag.Vegan => "Vegano",
        _ => flag.ToString()
    };
}
