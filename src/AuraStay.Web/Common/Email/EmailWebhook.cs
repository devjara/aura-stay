using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Email;

/// <summary>
/// La firma de los avisos de Resend, que usa el esquema de Svix: HMAC-SHA256
/// de <c>id.timestamp.cuerpo</c> con el secreto <c>whsec_…</c>.
/// </summary>
public static class WebhookSignature
{
    /// <summary>Lo más viejo que se acepta un aviso, para que no se pueda repetir uno capturado.</summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    public static bool IsValid(string? secret, string? id, string? timestamp, string? signatures, string body, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(signatures)
            || !long.TryParse(timestamp, out var seconds))
            return false;

        var sentAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
        if ((now - sentAt).Duration() > Tolerance)
            return false;

        byte[] key;
        try
        {
            key = Convert.FromBase64String(secret.StartsWith("whsec_", StringComparison.Ordinal) ? secret[6..] : secret);
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}"));

        foreach (var part in signatures.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = part.IndexOf(',');
            if (comma < 0 || part[..comma] != "v1")
                continue;

            try
            {
                if (CryptographicOperations.FixedTimeEquals(expected, Convert.FromBase64String(part[(comma + 1)..])))
                    return true;
            }
            catch (FormatException)
            {
            }
        }

        return false;
    }

    /// <summary>La firma que pondría Resend. Para las pruebas.</summary>
    public static string Sign(string secret, string id, string timestamp, string body)
    {
        var key = Convert.FromBase64String(secret.StartsWith("whsec_", StringComparison.Ordinal) ? secret[6..] : secret);
        return "v1," + Convert.ToBase64String(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}")));
    }
}

/// <summary>Aplica un aviso de entrega de Resend al correo de la bandeja que le corresponde.</summary>
public sealed class EmailEventHandler(AppDbContext db, TimeProvider time, ILogger<EmailEventHandler> log)
{
    /// <summary>Devuelve <c>false</c> si el aviso no se pudo leer.</summary>
    public async Task<bool> ApplyAsync(string body, CancellationToken ct = default)
    {
        string? type, emailId, bounceType;
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            var data = root.TryGetProperty("data", out var d) ? d : default;
            emailId = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("email_id", out var i) ? i.GetString() : null;
            bounceType = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("bounce", out var b)
                && b.ValueKind == JsonValueKind.Object && b.TryGetProperty("type", out var bt) ? bt.GetString() : null;
        }
        catch (JsonException)
        {
            return false;
        }

        if (string.IsNullOrEmpty(type) || string.IsNullOrEmpty(emailId))
            return false;

        var message = await db.EmailMessages.IgnoreQueryFilters().FirstOrDefaultAsync(m => m.ProviderMessageId == emailId, ct);
        if (message is null)
        {
            log.LogInformation("Aviso {Type} de Resend para un correo que no está en la bandeja ({Id}).", type, emailId);
            return true;
        }

        var now = time.GetUtcNow().UtcDateTime;
        switch (type)
        {
            case "email.delivered" when message.Status is EmailStatus.Sent or EmailStatus.Queued:
                message.Status = EmailStatus.Delivered;
                message.DeliveredAtUtc = now;
                message.LastError = null;
                break;

            case "email.delivery_delayed" when message.Status == EmailStatus.Sent:
                message.LastError = "El servidor del destinatario está retrasando la entrega.";
                break;

            case "email.bounced":
                message.Status = EmailStatus.Bounced;
                var permanent = !string.Equals(bounceType, "transient", StringComparison.OrdinalIgnoreCase);
                message.LastError = permanent ? "Rebotó: la dirección no existe o no acepta correo." : "Rebotó de forma pasajera (buzón lleno o servidor caído).";
                if (permanent)
                    await SuppressAsync(message.ToAddress, "bounced", emailId, now, ct);
                break;

            case "email.complained":
                message.Status = EmailStatus.Complained;
                message.LastError = "El destinatario lo marcó como spam.";
                await SuppressAsync(message.ToAddress, "complained", emailId, now, ct);
                break;

            case "email.failed":
                message.Status = EmailStatus.Failed;
                message.LastError = "El proveedor no pudo entregarlo.";
                break;

            default:
                return true;
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("Correo {Kind} a {To}: aviso {Type}.", message.Kind, message.ToAddress, type);
        return true;
    }

    private async Task SuppressAsync(string address, string reason, string emailId, DateTime now, CancellationToken ct)
    {
        if (await db.EmailSuppressions.AnyAsync(s => s.Address == address, ct)
            || db.EmailSuppressions.Local.Any(s => s.Address == address))
            return;

        db.EmailSuppressions.Add(new E.EmailSuppression
        {
            Id = Guid.CreateVersion7(),
            Address = address,
            Reason = reason,
            ProviderMessageId = emailId,
            CreatedAtUtc = now
        });
    }
}
