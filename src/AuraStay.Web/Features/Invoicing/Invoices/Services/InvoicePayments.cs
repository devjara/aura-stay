using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>Con qué se pagó cada cuenta, según los cobros registrados.</summary>
internal static class InvoicePayments
{
    /// <summary>
    /// Los cobros de cada cuenta, del primero al último, sin propinas y sin lo devuelto. Con <paramref name="until"/>, lo devuelto después no cuenta.
    /// </summary>
    public static async Task<ILookup<InvoiceRef, InvoiceReceipt>> ListAsync(AppDbContext db, IReadOnlyCollection<InvoiceRef> accounts, DateTime? until, CancellationToken ct)
    {
        List<Guid> Ids(InvoiceSource source) => [.. accounts.Where(a => a.Source == source).Select(a => a.Id)];
        var (stays, tables, events, single) = (Ids(InvoiceSource.Stay), Ids(InvoiceSource.Table), Ids(InvoiceSource.Event), Ids(InvoiceSource.EventPayment));

        var paid = await db.Payments.AsNoTracking()
            .Where(p => (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded) && p.PaymentType != PaymentType.Refund && p.PaymentType != PaymentType.Tip
                && ((p.BookingId != null && stays.Contains(p.BookingId.Value)) || (p.TableCheckId != null && tables.Contains(p.TableCheckId.Value))
                    || (p.InquiryId != null && events.Contains(p.InquiryId.Value)) || single.Contains(p.Id)))
            .OrderBy(p => p.PaidAtUtc).ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id, p.BookingId, p.TableCheckId, p.InquiryId, p.Provider, p.PaidAtUtc, p.Amount,
                Returned = db.Payments.Where(r => r.RefundsPaymentId == p.Id && r.Status == PaymentStatus.Succeeded && (until == null || r.PaidAtUtc < until)).Sum(r => (decimal?)r.Amount) ?? 0m
            }).ToListAsync(ct);

        var separate = single.ToHashSet();
        return paid.Where(p => p.Amount > p.Returned).ToLookup(
            p => p.BookingId is { } b ? new InvoiceRef(InvoiceSource.Stay, b)
                : p.TableCheckId is { } t ? new InvoiceRef(InvoiceSource.Table, t)
                : separate.Contains(p.Id) ? new InvoiceRef(InvoiceSource.EventPayment, p.Id)
                : new InvoiceRef(InvoiceSource.Event, p.InquiryId ?? Guid.Empty),
            p => new InvoiceReceipt(p.Provider, BillingRows.Local(p.PaidAtUtc), p.Amount - p.Returned));
    }

    /// <summary>Cómo se pagó una cuenta que ya no debe nada.</summary>
    public static InvoiceSettlement Settled(IEnumerable<InvoiceReceipt> receipts, CardKind? card) =>
        new([.. receipts.Select(r => new InvoicePayment(r.Means, r.Amount))]) { Card = card };
}
