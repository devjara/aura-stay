using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Email;

/// <summary>
/// La puerta de entrada de los correos: los redacta con la marca de la
/// propiedad, decide el remitente y los deja en la bandeja de salida. Quien
/// los entrega es <see cref="EmailDispatcher"/>. Cada operación abre su propio contexto y guarda solo su correo.
/// </summary>
public sealed class EmailOutbox(IDbContextFactory<AppDbContext> dbFactory, IOptions<EmailOptions> options, TimeProvider time, ILogger<EmailOutbox> log)
{
    /// <summary>
    /// Un enlace absoluto al panel. <c>null</c> si la instalación no tiene
    /// <c>Email:PublicBaseUrl</c>: sin él no hay a dónde mandar a nadie.
    /// </summary>
    public string? Link(string pathAndQuery)
    {
        var root = options.Value.PublicBaseUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(root, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return null;

        return root + (pathAndQuery.StartsWith('/') ? pathAndQuery : "/" + pathAndQuery);
    }

    /// <summary>El nombre, el color y el logo de la propiedad, con el logo en URL absoluta.</summary>
    public async Task<EmailBrand> BrandAsync(Guid propertyId, CancellationToken ct = default)
    {
        Features.Configuration.Appearance.Models.BrandSnapshot snapshot;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            snapshot = await BrandingCache.LoadAsync(db, propertyId, ct);
        var logo = snapshot.WideLogoUrl ?? snapshot.SquareLogoUrl;

        return new EmailBrand(
            string.IsNullOrWhiteSpace(snapshot.PropertyName) ? "AuraStay" : snapshot.PropertyName,
            snapshot.Color,
            logo is null ? null : Uri.TryCreate(logo, UriKind.Absolute, out _) ? logo : Link(logo));
    }

    /// <summary>
    /// Deja el correo en la bandeja y guarda. Si la dirección rebotó o marcó
    /// spam antes, queda como suprimido y no sale. Con <paramref name="dedupKey"/>, un segundo correo con la misma clave falla por repetido.
    /// </summary>
    public async Task<E.EmailMessage> EnqueueAsync(Guid propertyId, string kind, string to, string? toName,
        EmailContent content, Guid? relatedId, string? dedupKey = null, CancellationToken ct = default)
    {
        var address = EmailSenderRules.NormalizeAddress(to);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var property = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.Name, p.Slug })
            .FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("La propiedad del correo no existe.");

        var settings = await db.PropertyEmailSettings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);

        var sender = EmailSenderRules.Resolve(property.Name, property.Slug, settings, options.Value.PlatformDomain);
        var suppressed = await db.EmailSuppressions.AsNoTracking().AnyAsync(s => s.Address == address, ct);
        var now = time.GetUtcNow().UtcDateTime;

        var message = new E.EmailMessage
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            Kind = kind,
            ToAddress = address,
            ToName = string.IsNullOrWhiteSpace(toName) ? null : toName.Trim(),
            FromAddress = sender.From,
            ReplyTo = sender.ReplyTo,
            Subject = content.Subject,
            HtmlBody = content.Html,
            TextBody = content.Text,
            Status = suppressed ? EmailStatus.Suppressed : EmailStatus.Queued,
            LastError = suppressed ? "La dirección rebotó o marcó un correo como spam: ya no se le escribe." : null,
            RelatedEntityId = relatedId,
            DedupKey = dedupKey,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now
        };

        db.EmailMessages.Add(message);
        await db.SaveChangesAsync(ct);

        log.LogInformation("Correo {Kind} encolado para {To} ({Status}).", kind, address, message.Status);
        return message;
    }
}
