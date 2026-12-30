using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Categories;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>Lo que ve el huésped al escanear el QR de un restaurante.</summary>
public sealed record PublicMenuView(Venue Venue, IReadOnlyList<Dish> Dishes, Guid PropertyId);

/// <summary>
/// La carta pública de un restaurante, la que abre el QR.
/// </summary>
public sealed class PublicMenuReader(IDbContextFactory<AppDbContext> factory)
{
    /// <summary>Los restaurantes activos de una propiedad, con sus turnos.</summary>
    public async Task<IReadOnlyList<Venue>> VenuesAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var venues = await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Schedules).ThenInclude(s => s.Category)
            .Where(r => r.PropertyId == propertyId && r.IsActive && !r.IsDeleted)
            .OrderBy(r => r.Name)
            .ToListAsync(ct);

        return [.. venues.Select(v => MenuService.ToModel(v, hasHistory: false))];
    }

    /// <summary>La carta del restaurante, o <c>null</c> si no está abierto al público.</summary>
    public async Task<PublicMenuView?> ReadAsync(Guid venueId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var venue = await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Schedules).ThenInclude(s => s.Category)
            .FirstOrDefaultAsync(r => r.Id == venueId && r.IsActive && !r.IsDeleted, ct);

        if (venue is null)
            return null;

        var dishes = await db.Dishes.IgnoreQueryFilters().AsNoTracking()
            .Include(d => d.Tags)
            .Include(d => d.CustomTags)
            .Include(d => d.Category)
            .Include(d => d.Subcategory)
            .Where(d => d.RestaurantId == venueId && d.PropertyId == venue.PropertyId && d.IsAvailableToday)
            .ToListAsync(ct);

        return new PublicMenuView(
            MenuService.ToModel(venue, hasHistory: false),
            [
                .. dishes
                    .Select(MenuService.ToModel)
                    .OrderByCategory(d => d.Category)
                    .ThenBy(d => d.Name)
            ],
            venue.PropertyId);
    }
}

/// <summary>El PDF de la carta, listo para servirse.</summary>
public sealed record MenuPdfFile(string FileName, byte[] Content);

/// <summary>
/// El PDF de la carta, para la ruta <c>/menu/{id}/pdf</c>.
/// </summary>
public static class MenuPdfEndpoint
{
    public static async Task<MenuPdfFile?> ReadAsync(Guid venueId, bool isStaff,
        IDbContextFactory<AppDbContext> factory, AppDbContext scoped, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var file = await (
                from d in db.RestaurantMenuDocuments.IgnoreQueryFilters().AsNoTracking()
                join r in db.Restaurants.IgnoreQueryFilters() on d.RestaurantId equals r.Id
                where d.RestaurantId == venueId && r.IsActive && !r.IsDeleted
                select new MenuPdfFile(d.FileName, d.Content))
            .FirstOrDefaultAsync(ct);

        if (file is not null || !isStaff)
            return file;

        return await (
                from d in scoped.RestaurantMenuDocuments.AsNoTracking()
                join r in scoped.Restaurants on d.RestaurantId equals r.Id
                where d.RestaurantId == venueId
                select new MenuPdfFile(d.FileName, d.Content))
            .FirstOrDefaultAsync(ct);
    }
}

/// <summary>
/// Las direcciones de la carta pública: la que lleva su QR y la de su PDF.
/// </summary>
public static class MenuQr
{
    /// <summary>La ruta de la carta pública de un restaurante, relativa a la raíz del sitio.</summary>
    public static string PathFor(Guid venueId) => $"menu/{venueId}";

    /// <summary>La ruta del PDF de la carta, desde la raíz del sitio.</summary>
    public static string PdfPathFor(Guid venueId) => $"/menu/{venueId}/pdf";

}
