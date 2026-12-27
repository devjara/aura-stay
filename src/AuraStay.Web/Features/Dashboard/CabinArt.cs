namespace AuraStay.Web.Features.Dashboard;

/// <summary>
/// Qué cabaña ilustrada le toca a cada unidad: la misma en el directorio de
/// Reservas y en el detalle de la unidad, sin depender del nombre ni del orden
/// en que se listen.
/// </summary>
public static class CabinArt
{
    private static readonly string[] Variants = ["timber", "pergola", "stone", "porch", "vine"];

    /// <summary>La ilustración de cada unidad, repartidas en ciclo por antigüedad.</summary>
    public static IReadOnlyDictionary<Guid, string> Assign(IEnumerable<Guid> units) =>
        units.Distinct().Order().Select((id, index) => (id, index)).ToDictionary(u => u.id, u => Path(u.index));

    /// <summary>La ilustración de una unidad entre todas las de su propiedad.</summary>
    public static string For(Guid unit, IEnumerable<Guid> units) => Assign(units.Append(unit))[unit];

    private static string Path(int index) => $"/assets/images/cabins/cabin-{Variants[index % Variants.Length]}.webp";
}
