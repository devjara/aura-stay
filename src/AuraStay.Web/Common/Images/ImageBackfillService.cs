using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Common.Images;

/// <summary>
/// Al arrancar, sube a Cloudinary los logos y las fotos de objetos perdidos
/// que aún viven en la base y les borra los bytes. Una vez hecho, no hace nada.
/// </summary>
public sealed class ImageBackfillService(IServiceScopeFactory scopes, IImageStore images, ILogger<ImageBackfillService> log) : BackgroundService
{
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!images.IsConfigured)
        {
            log.LogWarning("Cloudinary no está configurado: los logos y las fotos que sigan en la base no se suben.");
            return;
        }

        try
        {
            var logos = await MoveLogosAsync(stoppingToken);
            var photos = await MovePhotosAsync(stoppingToken);
            if (logos + photos > 0)
                log.LogInformation("Subidas a Cloudinary {Logos} imágenes de marca y {Photos} fotos de objetos perdidos.", logos, photos);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Se interrumpió la subida a Cloudinary de las imágenes guardadas en la base; se reintenta en el próximo arranque.");
        }
    }

    /// <summary>Sube los logos y portadas que aún tienen bytes. Devuelve cuántos subió.</summary>
    public async Task<int> MoveLogosAsync(CancellationToken ct)
    {
        var moved = 0;
        while (true)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var batch = await db.PropertyLogos.IgnoreQueryFilters()
                .Where(l => l.Content != null && l.PublicId == null)
                .OrderBy(l => l.PropertyId).ThenBy(l => l.Variant)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) return moved;

            foreach (var logo in batch)
            {
                var stored = await images.UploadAsync(logo.Content!, logo.PropertyId, "branding", ImageAccess.Public, ct);
                logo.PublicId = stored.PublicId;
                logo.Version = stored.Version;
                logo.Content = null;
            }
            await db.SaveChangesAsync(ct);
            moved += batch.Count;
        }
    }

    /// <summary>Sube las fotos de objetos perdidos que aún tienen bytes, como privadas. Devuelve cuántas subió.</summary>
    public async Task<int> MovePhotosAsync(CancellationToken ct)
    {
        var moved = 0;
        while (true)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var batch = await db.LostItemPhotos.IgnoreQueryFilters()
                .Where(p => p.Data != null && p.PublicId == null)
                .OrderBy(p => p.LostItemId)
                .Select(p => new { Photo = p, p.Item!.PropertyId })
                .Take(BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0) return moved;

            foreach (var row in batch)
            {
                var stored = await images.UploadAsync(row.Photo.Data!, row.PropertyId, "lost-property", ImageAccess.Private, ct);
                row.Photo.PublicId = stored.PublicId;
                row.Photo.Data = null;
            }
            await db.SaveChangesAsync(ct);
            moved += batch.Count;
        }
    }
}
