using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Invoicing.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>El PDF propio que un negocio nos pide para sus facturas.</summary>
public sealed class InvoicePdfRequests(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, EmailOutbox outbox,
    IOptions<EmailOptions> email, ILogger<InvoicePdfRequests> log)
{
    public const int MaxNotes = 1000;

    /// <summary>Lo que ya se pidió, o nada.</summary>
    public async Task<InvoicePdfRequest?> GetAsync(CancellationToken ct = default)
    {
        var propertyId = access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.PropertyBilling.AsNoTracking().Where(b => b.PropertyId == propertyId).Select(b => new { b.PdfRequestNotes, b.PdfRequestedAtUtc }).FirstOrDefaultAsync(ct);
        return row is { PdfRequestNotes: { } notes, PdfRequestedAtUtc: { } at } ? new InvoicePdfRequest(notes, BillingRows.Local(at)) : null;
    }

    /// <summary>Guarda lo que quiere el negocio y nos avisa por correo. Pedirlo otra vez cambia lo anterior. Si el correo falla, la solicitud ya está guardada.</summary>
    public async Task SendAsync(string? notes, CancellationToken ct = default)
    {
        var propertyId = await access.BillingEditorAsync();
        if (InputSanitizer.MultilineText(notes) is not { Length: > 0 } clean)
            throw Refused("ErrPdfNotes");
        if (clean.Length > MaxNotes)
            throw Refused("ErrTooLong");

        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
            var row = await db.PropertyBilling.FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct);
            if (row is null)
                db.PropertyBilling.Add(row = new E.PropertyBilling { PropertyId = propertyId, Country = countries.Default.Country, UpdatedAtUtc = DateTime.UtcNow });
            (row.PdfRequestNotes, row.PdfRequestedAtUtc, row.PdfRequestedByUserId) = (clean, DateTime.UtcNow, access.UserId);
            await db.SaveChangesAsync(ct);
            await turn.CommitAsync(ct);
        }

        if (email.Value.SupportAddress.Trim() is not { Length: > 0 } support)
        {
            log.LogWarning("La propiedad {PropertyId} pidió su PDF y no hay Email:SupportAddress a dónde avisar.", propertyId);
            return;
        }

        try
        {
            var brand = await outbox.BrandAsync(propertyId, ct);
            await outbox.EnqueueAsync(propertyId, EmailTemplates.InvoicePdfKind, support, "AuraStay", EmailTemplates.InvoicePdf(brand, clean, outbox.Link("/invoicing/settings")), null, ct: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "La solicitud de PDF de {PropertyId} se guardó, pero no se pudo encolar el correo.", propertyId);
        }
    }
}
