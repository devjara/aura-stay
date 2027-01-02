using System.Linq.Expressions;
using AuraStay.Invoicing.Contracts;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Lee en qué van los timbres y cuida que no se toque lo que ya se mandó.</summary>
internal static class StampRows
{
    /// <summary>En qué va cada factura que se ha mandado a timbrar, sin cargar sus archivos.</summary>
    public static async Task<IReadOnlyDictionary<Guid, StampView>> ViewsAsync(AppDbContext db, IInvoicingCountries countries, Expression<Func<InvoiceStamp, bool>> which, CancellationToken ct)
    {
        var rows = await db.InvoiceStamps.AsNoTracking().Where(which)
            .Select(s => new { s.InvoiceId, s.State, s.FiscalId, s.StampedAt, s.Reason, s.Detail, s.NextAttemptAtUtc, s.RequestedAtUtc, s.RequestedByUserId, s.IsTest, s.Invoice!.Country }).ToListAsync(ct);

        return rows.ToDictionary(s => s.InvoiceId, s => new StampView(s.State, BillingRows.Local(s.RequestedAtUtc))
        {
            SentById = s.RequestedByUserId, FiscalId = s.FiscalId, StampedAt = s.StampedAt, Reason = s.Reason, Detail = s.Detail, IsTest = s.IsTest,
            NextAttemptAt = s.NextAttemptAtUtc is { } next ? BillingRows.Local(next) : null,
            Issue = s is { State: StampState.Rejected or StampState.Waiting, Reason: { } reason } ? countries.Find(s.Country)?.Stamp?.IssueOf(reason, s.Detail) : null
        });
    }

    /// <summary>Lo que se mandó a timbrar no se deshace sin más: el SAT puede tenerlo ya.</summary>
    public static async Task CheckUntouchedAsync(AppDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (await db.InvoiceStamps.AnyAsync(s => ids.Contains(s.InvoiceId) && s.State != StampState.Rejected, ct))
            throw InvoicingAccess.Refused("ErrStamped");
    }
}
