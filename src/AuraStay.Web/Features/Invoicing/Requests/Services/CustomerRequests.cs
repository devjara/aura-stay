using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Requests.Services;

/// <summary>Lo que pidieron y mandaron los clientes, puesto en la lista de Facturas.</summary>
internal static class CustomerRequests
{
    /// <summary>Añade a cada cuenta lo suyo y, aparte, a quienes ya mandaron sus datos y todavía no se pueden facturar.</summary>
    public static async Task<(IReadOnlyList<InvoiceAccount> Accounts, IReadOnlyList<WaitingGuest> Guests)> AddAsync(AppDbContext db,
        IReadOnlyList<InvoiceAccount> accounts, DateOnly since, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var rows = (await db.InvoiceCustomerData.AsNoTracking().Where(r => r.EndsOn >= since).ToListAsync(ct)).ToDictionary(CustomerDataRows.RefOf);
        if (rows.Count == 0)
            return (accounts, []);

        List<InvoiceAccount> listed = [.. accounts.Select(a => rows.TryGetValue(a.Ref, out var row) && CustomerDataRows.Read(row, now) is { } request
            && (request.Received ?? (object?)request.Link) is not null ? a with { Request = request } : a)];

        var shown = accounts.Where(a => a.Source == InvoiceSource.Stay).Select(a => a.Id).ToHashSet();
        var ids = rows.Values.Where(r => r is { BookingId: not null, ReceivedAtUtc: not null }).Select(r => r.BookingId!.Value).Where(id => !shown.Contains(id)).ToList();
        if (ids.Count == 0)
            return (listed, []);

        var stays = await db.Bookings.AsNoTracking()
            .Where(b => ids.Contains(b.Id) && (b.Status == BookingStatus.CheckedIn || b.Status == BookingStatus.CheckedOut && b.PaidAmount < b.TotalAmount)
                && !db.Invoices.Any(i => i.BookingId == b.Id && i.Status == InvoiceStatus.Prepared))
            .Select(b => new { b.Id, b.BookingCode, b.Status, b.CheckOut, b.TotalAmount, b.PaidAmount, b.Currency, Unit = b.Unit!.Name, First = b.Guest == null ? "" : b.Guest.FirstName, Last = b.Guest == null ? "" : b.Guest.LastName })
            .ToListAsync(ct);

        return (listed,
        [
            .. stays.OrderBy(s => s.CheckOut).ThenBy(s => s.BookingCode, StringComparer.Ordinal).Select(s => new WaitingGuest(s.Id,
                $"{s.First} {s.Last}".Trim() is { Length: > 0 } name ? name : InvoicingTexts.Get("UiNoName"), InvoicingTexts.Get("UiFromStay", s.BookingCode, s.Unit),
                s.CheckOut, s.TotalAmount, Math.Max(0m, s.TotalAmount - s.PaidAmount), s.Currency.Trim(), s.Status == BookingStatus.CheckedIn,
                CustomerDataRows.Received(rows[new InvoiceRef(InvoiceSource.Stay, s.Id)])!))
        ]);
    }
}
