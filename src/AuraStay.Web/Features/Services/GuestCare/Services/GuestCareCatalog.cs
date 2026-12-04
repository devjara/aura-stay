using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Lo que se puede pedir desde el portal y desde Atención al huésped.
/// </summary>
/// <remarks>
/// <para>
/// Platillos disponibles de los restaurantes activos, servicios premium y las
/// cinco asistencias rápidas. Las claves (<c>dish:{id}</c>,
/// <c>addon:{nombre}</c>, <c>assist:{nombre}</c>) son las que guarda cada
/// línea de pedido.
/// </para>
/// <para>
/// No es el catálogo propio de servicios (pendiente 8 de la bitácora): es una
/// proyección de la carta y de los extras. Las líneas de pedido copian nombre
/// y precio, así que cambiar esto no reescribe pedidos ya guardados.
/// </para>
/// </remarks>
public static class GuestCareCatalog
{
    public static async Task<IReadOnlyList<CareCatalogItem>> BuildAsync(
        IMenuCatalog menus, IReadOnlyList<BookingAddon> addons)
    {
        var catalog = new List<CareCatalogItem>();

        foreach (var venue in (await menus.VenuesAsync()).Where(x => x.IsActive))
            foreach (var dish in (await menus.DishesAsync(venue.Id)).Where(x => x.IsAvailableToday))
                catalog.Add(new("dish:" + dish.Id, dish.Name, dish.Price, CareCategory.Food, "Cocina", venue.Name));

        foreach (var addon in addons)
            catalog.Add(new("addon:" + addon.Name, addon.Name == "Masaje en suite" ? "Masaje relajante 60 min" : addon.Name,
                addon.UnitPrice, CareCategory.Spa, "Spa", "Servicios premium · " + addon.Name));

        foreach (var name in new[] { "Toallas", "Limpieza", "Hielo", "Pedir cuenta", "Falla de luz / agua" })
            catalog.Add(new("assist:" + name, name, 0, name.StartsWith("Falla") ? CareCategory.Maintenance : CareCategory.Assistance,
                name.StartsWith("Falla") ? "Mantenimiento" : name == "Pedir cuenta" ? "Recepción" : "Limpieza", "Asistencia rápida"));

        return catalog;
    }
}

/// <summary>
/// La carta y los extras de una propiedad concreta, sin pedir permisos.
/// </summary>
/// <remarks>
/// <para>
/// La lee el portal del huésped, donde no hay usuario del personal y el filtro
/// global por propiedad no tiene sesión de la que sacarla. Por eso la propiedad
/// es explícita y las consultas ignoran el filtro: <b>solo lectura</b>, y solo
/// lo que el huésped puede pedir.
/// </para>
/// <para>
/// Sustituye, para este uso, a <c>MenuMockService</c> y a los extras de
/// <c>BookingMockService</c>: antes el portal ofrecía la carta y los extras de
/// la maqueta, no los de la base.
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

    /// <summary>Los servicios premium activos de la propiedad, de <c>core.Addons</c>.</summary>
    public async Task<IReadOnlyList<BookingAddon>> AddonsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();

        return await db.Addons.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.PropertyId == propertyId && a.IsActive && !a.IsDeleted)
            .OrderBy(a => a.Name)
            .Select(a => new BookingAddon(a.Name, a.Price, 1))
            .ToListAsync();
    }
}
