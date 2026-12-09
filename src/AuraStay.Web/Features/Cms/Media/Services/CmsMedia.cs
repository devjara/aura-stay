using AuraStay.Web.Common.Images;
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
/// Lleva de la dirección estable de una imagen del sitio a Cloudinary. La ve
/// el público, sin sesión.
/// </summary>
public static class CmsMediaEndpoint
{
    /// <summary>La URL de Cloudinary de una imagen de una propiedad activa, o <c>null</c> si no existe.</summary>
    public static async Task<string?> LocateAsync(Guid id, IDbContextFactory<AppDbContext> factory, IImageStore images, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var stored = await (
                from m in db.MediaAssets.IgnoreQueryFilters().AsNoTracking()
                join p in db.Properties.IgnoreQueryFilters() on m.PropertyId equals p.Id
                where m.Id == id && p.IsActive
                select new { m.PublicId, m.Version })
            .FirstOrDefaultAsync(ct);

        return stored is null || images.PublicUrl(stored.PublicId, stored.Version) is not { Length: > 0 } url ? null : url;
    }
}
