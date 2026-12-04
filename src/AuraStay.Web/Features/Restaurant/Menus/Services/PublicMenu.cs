using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>Lo que ve el huésped al escanear el QR de un restaurante.</summary>
public sealed record PublicMenuView(Venue Venue, IReadOnlyList<Dish> Dishes);

/// <summary>
/// La carta pública de un restaurante, la que abre el QR.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sin sesión y solo lectura.</b> Quien escanea es un huésped o un
/// comensal de paso, sin usuario del personal, así que el filtro global por
/// propiedad no tiene de dónde sacar la propiedad. Por eso la consulta lo
/// ignora y se limita a un restaurante concreto, por su <c>Id</c>.
/// </para>
/// <para>
/// Solo enseña lo que el comensal puede pedir hoy: un restaurante apagado o
/// borrado no tiene carta pública, y los platillos agotados no salen.
/// </para>
/// </remarks>
public sealed class PublicMenuReader(IDbContextFactory<AppDbContext> factory)
{
    /// <summary>La carta del restaurante, o <c>null</c> si no está abierto al público.</summary>
    public async Task<PublicMenuView?> ReadAsync(Guid venueId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var venue = await db.Restaurants.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Schedules)
            .FirstOrDefaultAsync(r => r.Id == venueId && r.IsActive && !r.IsDeleted, ct);

        if (venue is null)
            return null;

        var dishes = await db.Dishes.IgnoreQueryFilters().AsNoTracking()
            .Include(d => d.Tags)
            .Where(d => d.RestaurantId == venueId && d.PropertyId == venue.PropertyId && d.IsAvailableToday)
            .ToListAsync(ct);

        return new PublicMenuView(
            MenuService.ToModel(venue, hasHistory: false),
            [
                .. dishes
                    .Select(d => new Dish(d.Id, d.RestaurantId, d.Name, d.Description, d.Category, d.Price,
                        [.. d.Tags.Select(t => t.Tag).OrderBy(t => t)], d.PhotoUrl, d.IsAvailableToday))
                    .OrderBy(d => d.Category)
                    .ThenBy(d => d.Name)
            ]);
    }
}

/// <summary>
/// El código QR de la carta, generado con QRCoder.
/// </summary>
public static class MenuQr
{
    /// <summary>La ruta de la carta pública de un restaurante, relativa a la raíz del sitio.</summary>
    public static string PathFor(Guid venueId) => $"menu/{venueId}";

    /// <summary>
    /// El QR de una dirección como PNG en <c>data:</c>, listo para un
    /// <c>&lt;img&gt;</c> y para descargarlo.
    /// </summary>
    /// <remarks>
    /// Corrección de errores nivel Q (25 %): un QR impreso en una mesa se
    /// mancha y se raya, y con ese margen sigue leyéndose. PNG y no SVG porque
    /// es lo que cualquier imprenta o editor de diseño acepta sin preguntar.
    /// </remarks>
    public static string PngDataUri(string url, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule);

        return "data:image/png;base64," + Convert.ToBase64String(png);
    }
}
