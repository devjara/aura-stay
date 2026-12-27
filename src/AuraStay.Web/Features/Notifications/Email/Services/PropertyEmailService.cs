using AuraStay.Web.Common.Security;
using System.Text.Json;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.Email.Services;

/// <summary>Cómo firma hoy sus correos la propiedad, para enseñarlo en pantalla.</summary>
public sealed record PropertyEmailView(
    string From,
    bool UsesCustomDomain,
    bool SendsForReal,
    string? SenderName,
    string? ReplyTo,
    string? CustomDomain,
    string CustomLocalPart,
    EmailDomainStatus? DomainStatus,
    IReadOnlyList<DnsRecord> DnsRecords,
    DateTime? DomainCheckedAtUtc,
    DateTime? DomainVerifiedAtUtc);

/// <summary>
/// El remitente de la propiedad y su dominio propio, si lo trae. Sin dominio
/// propio firma con el de AuraStay; con él, en cuanto el proveedor lo verifica.
/// </summary>
public sealed class PropertyEmailService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    IEmailDomainRegistry domains,
    IOptions<EmailOptions> options,
    TimeProvider time,
    IEditGuard guard, ILogger<PropertyEmailService> log)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa en la sesión.");

    public async Task<PropertyEmailView> GetAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = PropertyId;
        var property = await db.Properties.AsNoTracking().FirstAsync(p => p.Id == propertyId, ct);
        var settings = await db.PropertyEmailSettings.AsNoTracking().FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);
        var sender = EmailSenderRules.Resolve(property.Name, property.Slug, settings, options.Value.PlatformDomain);

        return new PropertyEmailView(
            sender.From,
            sender.UsesCustomDomain,
            domains.IsConfigured,
            settings?.SenderName,
            settings?.ReplyTo,
            settings?.CustomDomain,
            settings?.CustomLocalPart ?? "reservas",
            settings?.DomainStatus,
            Records(settings?.DnsRecordsJson),
            settings?.DomainCheckedAtUtc,
            settings?.DomainVerifiedAtUtc);
    }

    /// <summary>El nombre visible, la dirección de respuesta y lo que va antes de la arroba con el dominio propio.</summary>
    public async Task SaveSenderAsync(string? senderName, string? replyTo, string? localPart, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var name = string.IsNullOrWhiteSpace(senderName) ? null : senderName.Trim();
        if (name is { Length: > 100 })
            throw new InvalidOperationException("El nombre del remitente admite hasta 100 caracteres.");

        var reply = string.IsNullOrWhiteSpace(replyTo) ? null : EmailSenderRules.NormalizeAddress(replyTo);
        if (reply is not null && !new AuraStay.Web.Common.Validation.EmailAttribute().IsValid(reply))
            throw new InvalidOperationException("La dirección de respuesta no es un correo válido.");

        var local = string.IsNullOrWhiteSpace(localPart) ? "reservas" : localPart.Trim().ToLowerInvariant();
        if (!EmailSenderRules.IsValidLocalPart(local))
            throw new InvalidOperationException("Lo que va antes de la arroba solo admite letras, números, punto, guion y guion bajo.");

        var settings = await RowAsync(db, ct);
        settings.SenderName = name;
        settings.ReplyTo = reply;
        settings.CustomLocalPart = local;
        settings.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        log.LogInformation("Remitente de correo actualizado: nombre={Name} respuesta={ReplyTo} local={Local}.", name, reply, local);
    }

    /// <summary>Da de alta el dominio propio en el proveedor y guarda los registros DNS que pide.</summary>
    public async Task<PropertyEmailView> ConnectDomainAsync(string domain, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var clean = EmailSenderRules.NormalizeDomain(domain, options.Value.PlatformDomain)
            ?? throw new InvalidOperationException("Escribe un dominio válido, como tuhotel.com, sin http ni arroba.");

        var settings = await RowAsync(db, ct);
        if (settings.CustomDomain is not null)
            throw new InvalidOperationException("Ya hay un dominio conectado. Quítalo antes de conectar otro.");

        if (await db.PropertyEmailSettings.IgnoreQueryFilters().AnyAsync(s => s.CustomDomain == clean && s.PropertyId != PropertyId, ct))
            throw new InvalidOperationException("Ese dominio ya lo usa otra propiedad.");

        var created = await domains.CreateAsync(clean, ct);
        var now = time.GetUtcNow().UtcDateTime;

        settings.CustomDomain = clean;
        settings.ProviderDomainId = created.Id;
        Apply(settings, created, now);
        settings.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        log.LogInformation("Dominio {Domain} conectado al proveedor de correo ({Id}).", clean, created.Id);
        return await GetAsync(ct);
    }

    /// <summary>Le pide al proveedor que vuelva a mirar el DNS y guarda lo que encontró.</summary>
    public async Task<PropertyEmailView> CheckDomainAsync(CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var settings = await RowAsync(db, ct);
        if (settings.ProviderDomainId is null)
            throw new InvalidOperationException("No hay ningún dominio propio conectado.");

        if (settings.DomainStatus != EmailDomainStatus.Verified)
            await domains.VerifyAsync(settings.ProviderDomainId, ct);

        var current = await domains.GetAsync(settings.ProviderDomainId, ct);
        var now = time.GetUtcNow().UtcDateTime;
        Apply(settings, current, now);
        settings.UpdatedAtUtc = now;

        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    /// <summary>Quita el dominio propio: la propiedad vuelve a firmar con el de AuraStay.</summary>
    public async Task RemoveDomainAsync(CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var settings = await RowAsync(db, ct);
        if (settings.CustomDomain is null)
            return;

        if (settings.ProviderDomainId is { } id)
        {
            try
            {
                await domains.DeleteAsync(id, ct);
            }
            catch (EmailProviderException ex)
            {
                log.LogWarning("No se pudo borrar el dominio {Domain} en el proveedor: {Error}", settings.CustomDomain, ex.Message);
            }
        }

        log.LogInformation("Dominio {Domain} quitado; los correos vuelven a salir con el de AuraStay.", settings.CustomDomain);
        settings.CustomDomain = null;
        settings.ProviderDomainId = null;
        settings.DomainStatus = null;
        settings.DnsRecordsJson = null;
        settings.DomainCheckedAtUtc = null;
        settings.DomainVerifiedAtUtc = null;
        settings.UpdatedAtUtc = time.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Del estado del proveedor al nuestro: solo <c>verified</c> deja firmar con el dominio.</summary>
    public static EmailDomainStatus MapStatus(string providerStatus) => providerStatus switch
    {
        "verified" => EmailDomainStatus.Verified,
        "failed" => EmailDomainStatus.Failed,
        _ => EmailDomainStatus.Pending
    };

    private static void Apply(E.PropertyEmailSettings settings, ProviderDomain domain, DateTime now)
    {
        var status = MapStatus(domain.Status);
        if (status == EmailDomainStatus.Verified && settings.DomainStatus != EmailDomainStatus.Verified)
            settings.DomainVerifiedAtUtc = now;

        settings.DomainStatus = status;
        settings.DnsRecordsJson = JsonSerializer.Serialize(domain.Records, Json);
        settings.DomainCheckedAtUtc = now;
    }

    private static IReadOnlyList<DnsRecord> Records(string? json) =>
        string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<DnsRecord>>(json, Json) ?? [];

    private async Task<E.PropertyEmailSettings> RowAsync(AppDbContext db, CancellationToken ct)
    {
        var propertyId = PropertyId;
        var row = await db.PropertyEmailSettings.FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);
        if (row is not null)
            return row;

        row = new E.PropertyEmailSettings { PropertyId = propertyId, UpdatedAtUtc = time.GetUtcNow().UtcDateTime };
        db.PropertyEmailSettings.Add(row);
        return row;
    }
}
