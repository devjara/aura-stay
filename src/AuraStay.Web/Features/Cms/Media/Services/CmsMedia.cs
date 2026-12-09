using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Cms.Media.Services;

/// <summary>
/// La dirección pública de una imagen de la biblioteca y su lectura de vuelta.
/// </summary>
public static class CmsMediaPaths
{
    private const string Prefix = "/cms/media/";

    public static string Url(Guid id, DateTime createdAtUtc) => $"{Prefix}{id:N}?v={createdAtUtc.Ticks}";

    public static Guid? Parse(string? url)
    {
        if (url is null || !url.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var segment = url[Prefix.Length..];
        var query = segment.IndexOf('?');
        if (query >= 0) segment = segment[..query];
        return Guid.TryParseExact(segment, "N", out var id) ? id : null;
    }
}

/// <summary>
/// Sirve las imágenes del sitio sin sesión: las ve el público.
/// </summary>
public static class CmsMediaEndpoint
{
    public sealed record MediaFile(string ContentType, byte[] Content);

    /// <summary>La imagen de una propiedad activa, o <c>null</c> si no existe.</summary>
    public static async Task<MediaFile?> ReadAsync(Guid id, IDbContextFactory<AppDbContext> factory, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        return await (
                from m in db.MediaAssets.IgnoreQueryFilters().AsNoTracking()
                join p in db.Properties.IgnoreQueryFilters() on m.PropertyId equals p.Id
                where m.Id == id && p.IsActive
                select new MediaFile(m.ContentType, m.Content))
            .FirstOrDefaultAsync(ct);
    }
}
