using System.Security.Cryptography;
using AuraStay.Web.Common.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// Vuelve a mandar, sin nadie delante, los webhooks recientes que no llegaron. El reintento a mano sigue en <see cref="NotificationCenterService"/>.
/// </summary>
public sealed class WebhookRetrier(IDbContextFactory<AppDbContext> dbFactory, IDataProtectionProvider protection,
    WebhookSender sender, ILogger<WebhookRetrier> log)
{
    /// <summary>Cuántas veces sale un envío antes de quedar solo para reintento a mano.</summary>
    public const int MaxAttempts = 6;

    /// <summary>Un envío más viejo ya no se reintenta solo.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromDays(1);

    private const int Batch = 20;

    private readonly IDataProtector _secrets = protection.CreateProtector(NotificationCenterService.SecretPurpose);

    /// <summary>Cuánto se espera después de cada intento fallido.</summary>
    public static TimeSpan Delay(int attempts) => TimeSpan.FromMinutes(attempts switch { 1 => 1, 2 => 5, 3 => 30, 4 => 120, _ => 480 });

    /// <summary>Una pasada por todas las propiedades. Devuelve cuántos entregó.</summary>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        var oldest = now - Window;
        var failed = await db.WebhookDeliveries.IgnoreQueryFilters()
            .Where(d => d.CreatedAtUtc >= oldest && d.Attempts < MaxAttempts && (d.HttpStatus < 200 || d.HttpStatus >= 300)
                && db.WebhookEndpoints.IgnoreQueryFilters().Any(e => e.Id == d.WebhookEndpointId && e.IsActive))
            .OrderBy(d => d.CreatedAtUtc)
            .ToListAsync(ct);
        var due = failed.Where(d => (d.RetriedAtUtc ?? d.CreatedAtUtc) + Delay(d.Attempts) <= now).Take(Batch).ToList();

        if (due.Count == 0)
            return 0;

        var ids = due.Select(d => d.WebhookEndpointId!.Value).Distinct().ToArray();
        var endpoints = await db.WebhookEndpoints.IgnoreQueryFilters().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);
        var delivered = 0;

        foreach (var delivery in due)
        {
            var endpoint = endpoints[delivery.WebhookEndpointId!.Value];

            if (ReadSecret(endpoint) is { } secret && (await SendAgainAsync(db, sender, secret, delivery, endpoint, ct)).Successful)
                delivered++;
        }

        log.LogInformation("Reintento de webhooks: {Delivered} de {Total} entregados.", delivered, due.Count);
        return delivered;
    }

    /// <summary>Manda el mismo cuerpo con el mismo id y apunta el resultado en la misma fila.</summary>
    internal static async Task<WebhookResponse> SendAgainAsync(AppDbContext db, WebhookSender sender, string secret,
        E.WebhookDelivery delivery, E.WebhookEndpoint endpoint, CancellationToken ct)
    {
        var response = await sender.SendAsync(endpoint.Url, secret, delivery.EventType, delivery.Id, delivery.Payload, ct);

        delivery.PreviousHttpStatus = delivery.HttpStatus;
        delivery.HttpStatus = response.HttpStatus;
        delivery.LatencyMs = response.LatencyMs;
        delivery.ErrorMessage = response.Error;
        delivery.Attempts++;
        delivery.RetriedAtUtc = DateTime.UtcNow;

        endpoint.LastHttpStatus = response.HttpStatus;
        endpoint.LastTriggeredAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return response;
    }

    private string? ReadSecret(E.WebhookEndpoint endpoint)
    {
        try
        {
            return _secrets.Unprotect(endpoint.ProtectedSecret);
        }
        catch (CryptographicException ex)
        {
            log.LogWarning(ex, "No se pudo descifrar el secreto del webhook {Name}; no se reintenta hasta generar otro.", endpoint.Name);
            return null;
        }
    }
}
