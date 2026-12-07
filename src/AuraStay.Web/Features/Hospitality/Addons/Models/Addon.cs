using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Addons.Models;

/// <summary>
/// Un servicio premium tal y como lo necesita la pantalla que lo administra.
/// </summary>
public sealed record Addon
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>Precio unitario. Cómo se multiplica lo dice <see cref="PricingType"/>.</summary>
    public required decimal Price { get; init; }

    public required AddonPricingType PricingType { get; init; }

    public bool IsActive { get; init; } = true;


    /// <summary>Veces que se contrató este mes.</summary>
    public int SalesThisMonth { get; init; }

    /// <summary>Dinero que generó este mes.</summary>
    public decimal RevenueThisMonth { get; init; }

    /// <summary>
    /// Veces que se ha contratado en toda su historia.
    /// </summary>
    public int SalesEver { get; init; }

    /// <summary>«$1,200» o «Gratis», que es como se lee una cortesía.</summary>
    public bool IsComplimentary => Price <= 0m;

    public string PriceLabel => IsComplimentary ? "Gratis" : Money.Format(Price);

    public string PricingLabel => PricingType.Label();

    public string PricingCaption => PricingType.Caption();

    /// <summary>Dinero generado por venta, para leer la columna de un vistazo.</summary>
    public decimal AverageTicket => SalesThisMonth > 0
        ? Math.Round(RevenueThisMonth / SalesThisMonth, 2)
        : 0m;

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    public bool CanDelete => SalesEver == 0;
}

/// <summary>Cómo se multiplica el precio de un servicio premium, en palabras.</summary>
public static class AddonPricingText
{
    public static string Label(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "Por noche",
        AddonPricingType.PerGuest => "Por huésped",
        _ => "Por estancia"
    };

    /// <summary>El subtexto de la pill: qué multiplica, dicho en voz alta.</summary>
    public static string Caption(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "Multiplicado por noches",
        AddonPricingType.PerGuest => "Multiplicado por personas",
        _ => "Cargo único"
    };

    public static string BadgeClass(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "bg-info-transparent",
        AddonPricingType.PerGuest => "bg-purple-transparent",
        _ => "bg-primary-transparent"
    };

    public static string Icon(this AddonPricingType type) => type switch
    {
        AddonPricingType.PerNight => "ti ti-moon",
        AddonPricingType.PerGuest => "ti ti-users",
        _ => "ti ti-package"
    };

    /// <summary>
    /// Lo que costará el extra en una estancia concreta.
    /// </summary>
    public static decimal TotalFor(this AddonPricingType type, decimal price, int nights, int guests) =>
        type switch
        {
            AddonPricingType.PerNight => price * Math.Max(0, nights),
            AddonPricingType.PerGuest => price * Math.Max(0, guests),
            _ => price
        };
}
