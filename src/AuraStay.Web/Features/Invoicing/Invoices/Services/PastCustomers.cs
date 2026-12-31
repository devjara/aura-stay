using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>Los datos con que ya se le facturó a un cliente.</summary>
internal static class PastCustomers
{
    /// <summary>Añade a cada cuenta los datos de la última factura vigente del mismo correo y el mismo nombre.</summary>
    public static async Task<IReadOnlyList<InvoiceAccount>> AddAsync(AppDbContext db, BillingProfile billing, Guid propertyId, IReadOnlyList<InvoiceAccount> accounts, CancellationToken ct)
    {
        var latest = await LatestAsync(db, billing, propertyId, [.. accounts.Select(a => a.Email).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)], ct);
        return [.. accounts.Select(a => a.Email.Length > 0 && latest.TryGetValue(Key(a.Email, a.Name), out var past) ? a with { Past = past } : a)];
    }

    /// <summary>Los de un solo cliente, o <c>null</c> si todavía no tiene factura.</summary>
    public static async Task<PastCustomer?> FindAsync(AppDbContext db, BillingProfile billing, Guid propertyId, string email, string name, CancellationToken ct) =>
        email.Length > 0 ? (await LatestAsync(db, billing, propertyId, [email], ct)).GetValueOrDefault(Key(email, name)) : null;

    private static async Task<Dictionary<(string, string), PastCustomer>> LatestAsync(AppDbContext db, BillingProfile billing, Guid propertyId, IReadOnlyList<string> emails, CancellationToken ct)
    {
        if (billing.Rules is not { } rules || emails.Count == 0)
            return [];

        var invoices = db.Invoices.IgnoreQueryFilters().AsNoTracking().Where(i => i.PropertyId == propertyId && i.Type == InvoiceType.Invoice && i.Status == InvoiceStatus.Prepared && i.Country == billing.Country);
        List<(string Email, E.Invoice Invoice)> found = [];

        found.AddRange((await (from i in invoices
                               join b in db.Bookings on i.BookingId equals b.Id
                               join g in db.Guests on b.GuestId equals g.Id
                               where emails.Contains(g.Email)
                               select new { g.Email, Invoice = i }).ToListAsync(ct)).Select(x => (x.Email, x.Invoice)));
        found.AddRange((await (from i in invoices
                               join c in db.TableChecks on i.TableCheckId equals c.Id
                               join t in db.RestaurantReservations on c.RestaurantReservationId equals t.Id
                               where t.GuestEmail != null && emails.Contains(t.GuestEmail)
                               select new { Email = t.GuestEmail!, Invoice = i }).ToListAsync(ct)).Select(x => (x.Email, x.Invoice)));
        found.AddRange((await (from i in invoices
                               join q in db.PrivateEventInquiries on i.InquiryId equals q.Id
                               where emails.Contains(q.ClientEmail)
                               select new { Email = q.ClientEmail, Invoice = i }).ToListAsync(ct)).Select(x => (x.Email, x.Invoice)));

        return found.Where(f => f.Invoice.ForeignTaxId is not null || !rules.TaxIds.IsGeneric(f.Invoice.CustomerTaxId))
            .GroupBy(f => Key(f.Email, f.Invoice.AccountName))
            .ToDictionary(g => g.Key, g => Read(g.MaxBy(f => f.Invoice.CreatedAtUtc).Invoice, billing.Country));
    }

    private static (string, string) Key(string email, string name) => (email.Trim().ToUpperInvariant(), name.Trim().ToUpperInvariant());

    private static PastCustomer Read(E.Invoice row, string country) => new(new InvoiceCustomer
    {
        Kind = row.CustomerKind, Residence = row.ForeignCountry ?? country, TaxId = row.ForeignTaxId ?? row.CustomerTaxId, Name = row.CustomerName,
        Regime = row.CustomerRegime, Use = row.CustomerUse, PostalCode = row.CustomerPostalCode
    }, BillingRows.Local(row.CreatedAtUtc));
}
