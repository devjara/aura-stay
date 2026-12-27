using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>
/// Las lecturas que comparten la pantalla y el proceso de envío. Llevan la propiedad explícita porque el proceso corre sin sesión.
/// </summary>
public static class GuestEmailStore
{
    /// <summary>Las reglas de la propiedad. Las que falten se crean con su valor inicial y cuentan desde <paramref name="now"/>.</summary>
    public static async Task<List<E.GuestEmailRule>> RulesAsync(AppDbContext db, Guid propertyId, DateTime now, CancellationToken ct = default)
    {
        var rules = await ReadRulesAsync(db, propertyId, ct);
        var missing = GuestEmailKinds.All.Where(k => rules.All(r => r.Kind != k.Kind)).ToList();

        if (missing.Count == 0)
            return rules;

        db.GuestEmailRules.AddRange(missing.Select(k => new E.GuestEmailRule
        {
            PropertyId = propertyId,
            Kind = k.Kind,
            IsEnabled = k.OnByDefault,
            EnabledSinceUtc = now,
            DaysBefore = k.Kind == GuestEmailKinds.Arrival ? GuestEmailDraft.DefaultDays : null,
            ShowSteps = true,
            UpdatedAtUtc = now
        }));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsRace(ex))
        {
            db.ChangeTracker.Clear();
        }

        return await ReadRulesAsync(db, propertyId, ct);
    }

    private static Task<List<E.GuestEmailRule>> ReadRulesAsync(AppDbContext db, Guid propertyId, CancellationToken ct) =>
        db.GuestEmailRules.IgnoreQueryFilters().Where(r => r.PropertyId == propertyId).ToListAsync(ct);

    /// <summary>Los mensajes propios del alojamiento, uno por correo e idioma.</summary>
    public static IQueryable<E.NotificationTemplate> Messages(AppDbContext db, Guid propertyId)
    {
        var kinds = GuestEmailKinds.All.Select(k => k.Kind).ToArray();
        return db.NotificationTemplates.IgnoreQueryFilters()
            .Where(t => t.PropertyId == propertyId && t.Channel == NotifyChannel.Email && kinds.Contains(t.EventType));
    }

    /// <summary>Lo que el alojamiento aporta a sus correos. <paramref name="link"/> decide cómo quedan las rutas de sus imágenes.</summary>
    public static async Task<GuestEmailProperty> PropertyAsync(AppDbContext db, Guid propertyId, Func<string, string?> link, CancellationToken ct = default)
    {
        var brand = await BrandingCache.LoadAsync(db, propertyId, ct);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.DefaultLanguage, p.WhatsAppEnabled, p.WhatsAppNumber })
            .FirstAsync(ct);
        var replyTo = await db.PropertyEmailSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId)
            .Select(s => s.ReplyTo)
            .FirstOrDefaultAsync(ct);

        string? Url(string? path) => path is null ? null : Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? path : link(path);

        return new GuestEmailProperty(
            string.IsNullOrWhiteSpace(brand.PropertyName) ? "AuraStay" : brand.PropertyName,
            brand.Color ?? BrandRules.AuraStayColor,
            Url(brand.WideLogoUrl ?? brand.SquareLogoUrl),
            Url(brand.Settings.LoginCover == BrandDefaults.CustomCover && brand.CustomCoverUrl is { Length: > 0 } cover
                ? cover : GuestEmailTemplate.PlaceholderPath),
            property.WhatsAppEnabled && property.WhatsAppNumber is { Length: >= 8 } number ? number : null,
            !string.IsNullOrWhiteSpace(replyTo),
            brand.Settings.WifiName.Length > 0,
            property.DefaultLanguage.Trim());
    }
}
