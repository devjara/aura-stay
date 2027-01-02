using System.Linq.Expressions;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Guarda y lee las solicitudes de cancelación. Siempre dentro del turno de Facturación.</summary>
internal static class CancelRows
{
    /// <summary>Las solicitudes de cada factura, de la primera a la última.</summary>
    public static async Task<ILookup<Guid, CancelView>> ViewsAsync(AppDbContext db, IInvoicingCountries countries, Expression<Func<InvoiceCancellation, bool>> which, CancellationToken ct)
    {
        var rows = await db.InvoiceCancellations.AsNoTracking().Where(which).OrderBy(c => c.RequestedAtUtc)
            .Select(c => new { c.Id, c.InvoiceId, c.State, c.Reason, c.RequestedAtUtc, c.RequestedByUserId, c.ReplacementInvoiceId, c.ReceivedAtUtc, c.AnsweredAtUtc, c.IsExpired, HasReceipt = c.Receipt != null, c.Problem, c.KeptAtUtc, c.KeptByUserId, c.Invoice!.Country }).ToListAsync(ct);

        return rows.ToLookup(c => c.InvoiceId, c => new CancelView(c.Id, c.State, c.Reason, BillingRows.Local(c.RequestedAtUtc))
        {
            RequestedById = c.RequestedByUserId, ReplacementId = c.ReplacementInvoiceId, IsExpired = c.IsExpired, HasReceipt = c.HasReceipt, Problem = c.Problem, KeptById = c.KeptByUserId,
            AnsweredAt = c.AnsweredAtUtc is { } answered ? BillingRows.Local(answered) : null,
            KeptAt = c.KeptAtUtc is { } kept ? BillingRows.Local(kept) : null,
            AnswerBy = c.ReceivedAtUtc is { } received ? countries.Find(c.Country)?.Cancel?.AnswerBy(DateOnly.FromDateTime(BillingRows.Local(received))) : null
        });
    }

    /// <summary>La última solicitud de una factura. Es la que cuenta.</summary>
    public static Task<InvoiceCancellation?> LastAsync(AppDbContext db, Guid invoiceId, CancellationToken ct) =>
        db.InvoiceCancellations.Where(c => c.InvoiceId == invoiceId).OrderByDescending(c => c.RequestedAtUtc).FirstOrDefaultAsync(ct);

    /// <summary>No deja empezar otra cosa con una factura que se está cancelando.</summary>
    public static async Task CheckIdleAsync(AppDbContext db, Guid invoiceId, CancellationToken ct)
    {
        if (await LastAsync(db, invoiceId, ct) is { State: not CancelState.Kept })
            throw InvoicingAccess.Refused("ErrCancelling");
    }

    /// <summary>Deja pedida la cancelación. Con <see cref="CancelReason.Replaced"/> espera a que se timbre la que la sustituye.</summary>
    public static InvoiceCancellation Ask(AppDbContext db, Invoice invoice, CancelReason reason, Guid? replacement, Guid? userId, DateTime nowUtc)
    {
        var isHeld = reason == CancelReason.Replaced;
        var row = new InvoiceCancellation
        {
            Id = Guid.CreateVersion7(), InvoiceId = invoice.Id, PropertyId = invoice.PropertyId, ReplacementInvoiceId = replacement, Reason = reason,
            State = isHeld ? CancelState.Held : CancelState.Sending, RequestedAtUtc = nowUtc, RequestedByUserId = userId, NextAttemptAtUtc = isHeld ? null : nowUtc
        };
        db.InvoiceCancellations.Add(row);
        return row;
    }

    /// <summary>Si se deshace la que iba a sustituir a otra, la otra se queda como estaba.</summary>
    public static async Task ReleaseAsync(AppDbContext db, IReadOnlyCollection<Guid> undone, CancellationToken ct)
    {
        var held = db.InvoiceCancellations.Where(c => c.State == CancelState.Held && c.ReplacementInvoiceId != null && undone.Contains(c.ReplacementInvoiceId.Value));
        var originals = await held.Select(c => c.InvoiceId).ToListAsync(ct);
        if (originals.Count == 0)
            return;
        await held.ExecuteDeleteAsync(ct);
        await db.Invoices.Where(i => originals.Contains(i.Id)).ExecuteUpdateAsync(set => set.SetProperty(i => i.IsSuperseded, false), ct);
    }

    /// <summary>La que iba a sustituir a otra se volvió a corregir: su lugar lo toma la nueva.</summary>
    public static async Task HandOverAsync(AppDbContext db, Guid from, Invoice to, DateTime nowUtc, CancellationToken ct)
    {
        foreach (var row in await db.InvoiceCancellations.Include(c => c.Invoice).Where(c => c.ReplacementInvoiceId == from).ToListAsync(ct))
        {
            row.ReplacementInvoiceId = to.Id;
            if (row.State == CancelState.Held && !IsSameCustomer(row.Invoice!, to))
                (row.Reason, row.State, row.NextAttemptAtUtc) = (CancelReason.Duplicate, CancelState.Sending, nowUtc);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>A nombre de otro, el SAT no la admite como sustitución.</summary>
    public static bool IsSameCustomer(Invoice one, Invoice other) =>
        one.CustomerTaxId == other.CustomerTaxId && one.ForeignCountry == other.ForeignCountry && one.ForeignTaxId == other.ForeignTaxId;

    /// <summary>Si antes de timbrarla hay que esperar a que se cancele la anterior.</summary>
    public static async Task<bool> WaitsAsync(AppDbContext db, Invoice invoice, CancellationToken ct)
    {
        var previous = invoice.Type == InvoiceType.CreditNote ? null : invoice.OriginalInvoiceId;
        while (previous is { } id)
        {
            var older = await db.Invoices.AsNoTracking().Where(i => i.Id == id).Select(i => new { i.Status, i.OriginalInvoiceId, IsStamped = db.InvoiceStamps.Any(s => s.InvoiceId == id && s.FiscalId != null) }).FirstAsync(ct);
            if (older.IsStamped)
                return older.Status == InvoiceStatus.Prepared && await LastAsync(db, id, ct) is not { Reason: CancelReason.Replaced };
            previous = older.OriginalInvoiceId;
        }
        return false;
    }
}
