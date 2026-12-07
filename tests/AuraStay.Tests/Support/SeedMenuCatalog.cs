using AuraStay.Web.Common.Persistence.Seed;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;

namespace AuraStay.Tests.Support;

/// <summary>
/// La carta de la semilla, en memoria, para las pruebas que no necesitan SQL.
/// </summary>
public sealed class SeedMenuCatalog : IMenuCatalog
{
    private List<Venue> _venues = [.. RestaurantSeed.Venues];

    public Task<IReadOnlyList<Venue>> VenuesAsync() => Task.FromResult<IReadOnlyList<Venue>>(_venues);

    public Task<IReadOnlyList<Dish>> DishesAsync(Guid venueId) =>
        Task.FromResult<IReadOnlyList<Dish>>([.. RestaurantSeed.Dishes.Where(d => d.VenueId == venueId)]);

    /// <summary>Apaga todos los restaurantes, como haría gerencia al cerrar la temporada.</summary>
    public void CloseAll() => _venues = [.. _venues.Select(v => v with { IsActive = false })];
}
