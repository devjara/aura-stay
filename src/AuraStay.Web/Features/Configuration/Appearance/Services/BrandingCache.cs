using System.Collections.Concurrent;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca de cada propiedad, guardada en memoria, para pintarla en cada
/// página sin una consulta por petición.
/// </summary>
/// <remarks>
/// <para>
/// Singleton, como <c>AccessGrantCache</c>. Lee con un contexto propio y sin
/// filtros, por el id de la propiedad que le pasan: lo llaman
/// <c>App.razor</c>, antes de que haya circuito, y las páginas del huésped,
/// que no tienen sesión.
/// </para>
/// <para>
/// <see cref="BrandingService"/> la invalida al guardar, así que quien cambia
/// la marca la ve al recargar. Las demás sesiones abiertas la ven al cumplirse
/// <see cref="Lifetime"/>.
/// </para>
/// <para>
/// <b>Si la base falla, la página se pinta igual</b> con la marca de AuraStay:
/// un color no vale una página en blanco.
/// </para>
/// </remarks>
public sealed class BrandingCache(IServiceScopeFactory scopes, ILogger<BrandingCache> log)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<Guid, (DateTime At, BrandSnapshot Brand)> _entries = new();

    /// <summary>La marca de la propiedad, o la de AuraStay si no hay propiedad.</summary>
    public async Task<BrandSnapshot> ForAsync(Guid? propertyId, CancellationToken ct = default)
    {
        if (propertyId is not { } id)
            return BrandSnapshot.None;

        if (_entries.TryGetValue(id, out var entry) && DateTime.UtcNow - entry.At < Lifetime)
            return entry.Brand;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var brand = await LoadAsync(db, id, ct);

            _entries[id] = (DateTime.UtcNow, brand);
            return brand;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "No se pudo leer la marca de la propiedad {PropertyId}: se usa la de AuraStay.", id);
            return BrandSnapshot.None;
        }
    }

    /// <summary>Olvida la marca guardada: la próxima página la vuelve a leer.</summary>
    public void Invalidate(Guid propertyId) => _entries.TryRemove(propertyId, out _);

    /// <summary>
    /// La consulta, aparte para poder probarla con un contexto de prueba.
    /// </summary>
    public static async Task<BrandSnapshot> LoadAsync(AppDbContext db, Guid propertyId, CancellationToken ct = default)
    {
        var color = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => p.BrandColor)
            .FirstOrDefaultAsync(ct);

        var logos = await db.PropertyLogos.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.PropertyId == propertyId)
            .Select(l => new { l.Variant, l.UploadedAtUtc })
            .ToListAsync(ct);

        string? UrlOf(LogoVariant variant) =>
            logos.FirstOrDefault(l => l.Variant == variant) is { } logo
                ? BrandingPaths.LogoUrl(propertyId, variant, logo.UploadedAtUtc)
                : null;

        return new BrandSnapshot(
            color is null ? null : BrandRules.RgbTriplet(color),
            UrlOf(LogoVariant.Wide),
            UrlOf(LogoVariant.Square));
    }
}

/// <summary>Las rutas donde se sirven los logos.</summary>
public static class BrandingPaths
{
    public static string Segment(LogoVariant variant) => variant == LogoVariant.Wide ? "wide" : "square";

    public static LogoVariant? Parse(string segment) => segment switch
    {
        "wide" => LogoVariant.Wide,
        "square" => LogoVariant.Square,
        _ => null
    };

    /// <summary><c>/branding/{propiedad}/logo/{forma}?v={hora de subida}</c>.</summary>
    public static string LogoUrl(Guid propertyId, LogoVariant variant, DateTime uploadedAtUtc) =>
        $"/branding/{propertyId}/logo/{Segment(variant)}?v={uploadedAtUtc.Ticks}";
}
