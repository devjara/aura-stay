using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Seed;

/// <summary>
/// El catálogo de servicios con que arranca cada propiedad.
/// </summary>
/// <remarks>
/// <para>
/// Las asistencias conservan los nombres de la lista que antes estaba escrita
/// en el código («Toallas», «Limpieza», «Hielo», «Pedir cuenta», «Falla de
/// luz / agua»), para que el huésped vea lo mismo que veía.
/// </para>
/// <para>
/// El spa ya no sale de los extras de reserva. Aquellos incluían «Traslado
/// aeropuerto» y «Cuna para bebé» bajo la etiqueta Spa. Ahora son servicios
/// de spa de verdad; el masaje de 60 minutos conserva su precio, 1 200.
/// </para>
/// </remarks>
public static class ServiceCatalogSeed
{
    public sealed record Entry(string Name, string? Description, ServiceCategory Category, string Area, decimal Price);

    public static readonly IReadOnlyList<Entry> Items =
    [
        new("Masaje relajante 60 min", "Aceites tibios y presión suave, en el spa o en tu habitación.", ServiceCategory.Spa, "Spa", 1200m),
        new("Masaje de tejido profundo 90 min", "Para espalda y piernas después de un día de playa.", ServiceCategory.Spa, "Spa", 1650m),
        new("Facial hidratante 50 min", "Limpieza, exfoliación y mascarilla de aloe.", ServiceCategory.Spa, "Spa", 950m),
        new("Ritual de pareja en suite", "Dos masajes de 60 minutos a la vez, con espumoso.", ServiceCategory.Spa, "Spa", 2600m),

        new("Toallas", "Juego extra de toallas de baño o de playa.", ServiceCategory.Assistance, "Limpieza", 0m),
        new("Limpieza", "Arreglo de la habitación a la hora que elijas.", ServiceCategory.Assistance, "Limpieza", 0m),
        new("Hielo", "Cubeta de hielo y agua fría.", ServiceCategory.Assistance, "Limpieza", 0m),
        new("Pedir cuenta", "Recepción te prepara el estado de cuenta.", ServiceCategory.Assistance, "Recepción", 0m),

        new("Falla de luz / agua", "Avísanos y mantenimiento va en seguida.", ServiceCategory.Maintenance, "Mantenimiento", 0m)
    ];
}
