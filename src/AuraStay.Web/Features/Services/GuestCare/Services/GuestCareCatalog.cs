using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.Catalog.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Lo que se puede pedir desde el portal y desde Atención al huésped.
/// </summary>
/// <remarks>
/// <para>
/// Dos fuentes, cada una con su dueño. Los alimentos son los platillos
/// disponibles de los restaurantes activos (<c>dish:{id}</c>). El resto es el
/// catálogo propio de servicios (<c>service:{id}</c>, desde el 4 de
/// diciembre de 2026): spa, asistencia y mantenimiento, que gerencia
/// administra en su pantalla.
/// </para>
/// <para>
/// Antes los servicios se proyectaban de los extras de reserva y de cinco
/// asistencias escritas en el código. Esas claves viejas (<c>addon:…</c> y
/// <c>assist:…</c>) siguen en las líneas de los pedidos ya guardados, que
/// guardan copia de clave, nombre y precio. Nadie las vuelve a leer del
/// catálogo.
/// </para>
/// </remarks>
public static class GuestCareCatalog
{
    public static async Task<IReadOnlyList<CareCatalogItem>> BuildAsync(
        IMenuCatalog menus, IReadOnlyList<ServiceItem> services)
    {
        var catalog = new List<CareCatalogItem>(await DishesAsync(menus));
        catalog.AddRange(ServiceCatalogRules.ToCatalog(services));
        return catalog;
    }

    /// <summary>
    /// La proyección anterior: platillos, extras de reserva como spa y cinco
    /// asistencias fijas.
    /// </summary>
    /// <remarks>
    /// Solo la usa <c>GuestCareMockService</c>, que existe para las pruebas y
    /// conserva sus pedidos de ejemplo con las claves de entonces.
    /// </remarks>
    public static async Task<IReadOnlyList<CareCatalogItem>> LegacyBuildAsync(
        IMenuCatalog menus, IReadOnlyList<BookingAddon> addons)
    {
        var catalog = new List<CareCatalogItem>(await DishesAsync(menus));

        foreach (var addon in addons)
            catalog.Add(new("addon:" + addon.Name, addon.Name == "Masaje en suite" ? "Masaje relajante 60 min" : addon.Name,
                addon.UnitPrice, CareCategory.Spa, "Spa", "Servicios premium · " + addon.Name));

        foreach (var name in new[] { "Toallas", "Limpieza", "Hielo", "Pedir cuenta", "Falla de luz / agua" })
            catalog.Add(new("assist:" + name, name, 0, name.StartsWith("Falla") ? CareCategory.Maintenance : CareCategory.Assistance,
                name.StartsWith("Falla") ? "Mantenimiento" : name == "Pedir cuenta" ? "Recepción" : "Limpieza", "Asistencia rápida"));

        return catalog;
    }

    private static async Task<IReadOnlyList<CareCatalogItem>> DishesAsync(IMenuCatalog menus)
    {
        var dishes = new List<CareCatalogItem>();

        foreach (var venue in (await menus.VenuesAsync()).Where(x => x.IsActive))
            foreach (var dish in (await menus.DishesAsync(venue.Id)).Where(x => x.IsAvailableToday))
                dishes.Add(new("dish:" + dish.Id, dish.Name, dish.Price, CareCategory.Food, "Cocina", venue.Name));

        return dishes;
    }
}

/// <summary>
/// La carta de una propiedad concreta, sin pedir permisos.
/// </summary>
/// <remarks>
/// <para>
/// La lee el portal del huésped, donde no hay usuario del personal y el filtro
/// global por propiedad no tiene sesión de la que sacarla. Por eso la propiedad
/// es explícita y las consultas ignoran el filtro: <b>solo lectura</b>, y solo
/// lo que el huésped puede pedir.
/// </para>
/// </remarks>
public sealed class PropertyMenuCatalog(IDbContextFactory<AppDbContext> factory, Guid propertyId) : IMenuCatalog
{
    public async Task<IReadOnlyList<Venue>> VenuesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();

        var rows = await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Schedules)
            .Where(r => r.PropertyId == propertyId && !r.IsDeleted)
            .OrderBy(r => r.Name)
            .ToListAsync();

        return [.. rows.Select(r => MenuService.ToModel(r, hasHistory: false))];
    }

    public async Task<IReadOnlyList<Dish>> DishesAsync(Guid venueId)
    {
        await using var db = await factory.CreateDbContextAsync();

        var rows = await db.Dishes.IgnoreQueryFilters().AsNoTracking()
            .Include(d => d.Tags)
            .Where(d => d.PropertyId == propertyId && d.RestaurantId == venueId)
            .OrderBy(d => d.Name)
            .ToListAsync();

        return [.. rows.Select(d => new Dish(d.Id, d.RestaurantId, d.Name, d.Description, d.Category, d.Price,
            [.. d.Tags.Select(t => t.Tag)], d.PhotoUrl, d.IsAvailableToday))];
    }
}
