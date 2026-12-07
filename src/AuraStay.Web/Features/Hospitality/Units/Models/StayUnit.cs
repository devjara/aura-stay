using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Units.Models;

/// <summary>
/// Una unidad alojable tal y como la necesita la pantalla que la administra.
/// </summary>
public sealed record StayUnit
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Identificador para la web pública. Único por propiedad.</summary>
    public required string Slug { get; init; }

    public string? Description { get; init; }

    public required Guid CategoryId { get; init; }

    public required string CategoryName { get; init; }

    /// <summary>Tarifa por noche cuando ninguna regla de tarifa la pisa.</summary>
    public required decimal BasePrice { get; init; }

    /// <summary>Tope de venta en adultos, no la ocupación de una reserva concreta.</summary>
    public required int MaxAdults { get; init; }

    /// <summary>Plazas extra para menores: sofá cama, cuna.</summary>
    public required int MaxChildren { get; init; }

    public int? AreaSqm { get; init; }

    public required UnitStatus Status { get; init; }

    public IReadOnlyList<UnitPhoto> Photos { get; init; } = [];

    public IReadOnlyList<UnitAmenityRef> Amenities { get; init; } = [];

    /// <summary>
    /// Reservas que la citan, de toda su historia.
    /// </summary>
    public int BookingsEver { get; init; }

    /// <summary>Huéspedes que caben, adultos y menores juntos.</summary>
    public int Capacity => MaxAdults + MaxChildren;

    /// <summary>«2 ad · 1 ni», o «2 ad» cuando no admite menores.</summary>
    public string CapacityLabel => MaxChildren > 0
        ? $"{MaxAdults} ad · {MaxChildren} ni"
        : $"{MaxAdults} ad";

    public string AreaLabel => AreaSqm is { } sqm ? $"{sqm} m²" : "— m²";

    public string PriceLabel => Money.Format(BasePrice);

    public int PhotoCount => Photos.Count;

    public int AmenityCount => Amenities.Count;

    /// <summary>La foto marcada como portada, o la primera si ninguna lo está.</summary>
    public UnitPhoto? Cover =>
        Photos.FirstOrDefault(p => p.IsCover) ?? Photos.FirstOrDefault();

    public bool HasCover => Cover is not null;

    /// <summary>
    /// Está lista para publicarse en web.
    /// </summary>
    public bool IsPublishable => Status == UnitStatus.Active && HasCover;

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    public bool CanDelete => BookingsEver == 0;
}

/// <summary>Una foto de la galería de una unidad.</summary>
public sealed record UnitPhoto
{
    public required Guid Id { get; init; }

    public required string Url { get; init; }

    public string? AltText { get; init; }

    public bool IsCover { get; init; }

    public int SortOrder { get; init; }
}

/// <summary>Una amenidad del catálogo, y si la unidad la tiene.</summary>
public sealed record UnitAmenityRef
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Clase del icono, ya resuelta. Ver <see cref="AmenityIcons"/>.</summary>
    public string? IconKey { get; init; }

    public string Icon => AmenityIcons.Resolve(IconKey, Name);
}

/// <summary>Cómo se lee cada estado de una unidad.</summary>
public static class UnitStatusText
{
    public static string Label(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "Activa",
        UnitStatus.Maintenance => "Mantenimiento",
        _ => "Inactiva"
    };

    /// <summary>Qué significa de verdad, para el subtexto del selector.</summary>
    public static string Caption(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "Se vende y se publica en la web",
        UnitStatus.Maintenance => "Fuera de venta temporalmente; sigue en el calendario",
        _ => "Retirada del inventario; no se publica ni se vende"
    };

    public static string BadgeClass(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "bg-success-transparent",
        UnitStatus.Maintenance => "bg-warning-transparent",
        _ => "bg-light text-muted"
    };

    public static string Icon(this UnitStatus status) => status switch
    {
        UnitStatus.Active => "ti ti-circle-check",
        UnitStatus.Maintenance => "ti ti-tools",
        _ => "ti ti-circle-off"
    };
}

/// <summary>
/// El icono de una amenidad, a partir de su clave o de su nombre.
/// </summary>
public static class AmenityIcons
{
    /// <summary>El icono por defecto cuando no se reconoce nada.</summary>
    public const string Fallback = "ti ti-circle-dot";

    /// <summary>
    /// Palabras que delatan un icono, de la más específica a la más general.
    /// </summary>
    private static readonly (string Needle, string Icon)[] ByName =
    [
        ("wifi", "ti ti-wifi"),
        ("wi-fi", "ti ti-wifi"),
        ("internet", "ti ti-wifi"),
        ("aire", "ti ti-air-conditioning"),
        ("clima", "ti ti-air-conditioning"),
        ("alberca", "ti ti-pool"),
        ("piscina", "ti ti-pool"),
        ("jacuzzi", "ti ti-bath"),
        ("tina", "ti ti-bath"),
        ("vista", "ti ti-binoculars"),
        ("terraza", "ti ti-deer"),
        ("balcón", "ti ti-building-arch"),
        ("cocina", "ti ti-tools-kitchen-2"),
        ("mascota", "ti ti-paw"),
        ("pet", "ti ti-paw"),
        ("accesible", "ti ti-wheelchair"),
        ("estacionamiento", "ti ti-car"),
        ("parking", "ti ti-car"),
        ("desayuno", "ti ti-coffee"),
        ("caja", "ti ti-lock"),
        ("tv", "ti ti-device-tv"),
        ("televisión", "ti ti-device-tv"),
        ("escritorio", "ti ti-desk"),
        ("gimnasio", "ti ti-barbell"),
        ("chimenea", "ti ti-flame"),
        ("mar", "ti ti-beach"),
        ("playa", "ti ti-beach"),
        ("jardín", "ti ti-plant")
    ];

    public static string Resolve(string? iconKey, string name)
    {
        if (!string.IsNullOrWhiteSpace(iconKey))
        {
            return iconKey.StartsWith("ti ", StringComparison.Ordinal)
                ? iconKey
                : $"ti ti-{iconKey.Trim()}";
        }

        if (string.IsNullOrWhiteSpace(name))
            return Fallback;

        var haystack = name.ToLowerInvariant();

        foreach (var (needle, icon) in ByName)
        {
            if (haystack.Contains(needle, StringComparison.Ordinal))
                return icon;
        }

        return Fallback;
    }
}
