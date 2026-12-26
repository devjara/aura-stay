using AuraStay.Web.Common.Domain;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>
/// El catálogo de servicios con que arranca cada propiedad.
/// </summary>
public static class ServiceCatalogSeed
{
    public sealed record Entry(string Name, string? Description, CategoryTag Category, string Area, decimal Price);

    public static readonly IReadOnlyList<Entry> Items =
    [
        new("Masaje relajante 60 min", "Aceites tibios y presión suave, en el spa o en tu habitación.", ServiceTags.Spa, "Spa", 1200m),
        new("Masaje de tejido profundo 90 min", "Para espalda y piernas después de un día de playa.", ServiceTags.Spa, "Spa", 1650m),
        new("Facial hidratante 50 min", "Limpieza, exfoliación y mascarilla de aloe.", ServiceTags.Spa, "Spa", 950m),
        new("Ritual de pareja en suite", "Dos masajes de 60 minutos a la vez, con espumoso.", ServiceTags.Spa, "Spa", 2600m),

        new("Toallas", "Juego extra de toallas de baño o de playa.", ServiceTags.Assistance, "Limpieza", 0m),
        new("Limpieza", "Arreglo de la habitación a la hora que elijas.", ServiceTags.Assistance, "Limpieza", 0m),
        new("Hielo", "Cubeta de hielo y agua fría.", ServiceTags.Assistance, "Limpieza", 0m),
        new("Pedir cuenta", "Recepción te prepara el estado de cuenta.", ServiceTags.Assistance, "Recepción", 0m),

        new("Falla de luz / agua", "Avísanos y mantenimiento va en seguida.", ServiceTags.Maintenance, "Mantenimiento", 0m)
    ];
}
