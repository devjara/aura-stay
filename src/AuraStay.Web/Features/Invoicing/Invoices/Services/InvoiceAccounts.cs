using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>Qué cuentas se pueden facturar.</summary>
internal static class InvoiceAccounts
{
    /// <summary>Las cuentas ya pagadas y sin factura. Con <paramref name="only"/>, solo esa.</summary>
    public static async Task<IReadOnlyList<InvoiceAccount>> ListAsync(AppDbContext db, BillingProfile billing, DateTime since,
        InvoiceRef? only, CancellationToken ct)
    {
        List<InvoiceAccount> accounts = [];
        var id = only?.Id;

        if (only is null or { Source: InvoiceSource.Stay })
        {
            var firstDay = DateOnly.FromDateTime(since);
            var stays = await (
                from b in db.Bookings.AsNoTracking()
                join u in db.Units.IgnoreQueryFilters().AsNoTracking() on b.UnitId equals u.Id
                join g in db.Guests.AsNoTracking() on b.GuestId equals g.Id into guests
                from g in guests.DefaultIfEmpty()
                where b.Status == BookingStatus.CheckedOut && b.TotalAmount > 0m && b.PaidAmount >= b.TotalAmount
                    && (id == null ? b.CheckOut >= firstDay : b.Id == id)
                    && !db.Invoices.Any(i => i.BookingId == b.Id && (i.Status == InvoiceStatus.Prepared || i.CancelReason == CancelReason.NotDone))
                    && !db.InvoiceLines.Any(l => l.BookingId == b.Id && (l.Invoice!.Status == InvoiceStatus.Prepared || l.Invoice.CancelReason == CancelReason.NotDone))
                select new
                {
                    Booking = b,
                    Unit = u.Name,
                    First = g != null ? g.FirstName : "",
                    Last = g != null ? g.LastName : "",
                    Email = g != null ? g.Email : "",
                    Phone = g != null ? g.PhoneNational : null,
                    PhoneCountry = g != null ? g.PhoneCountryCode : null,
                    Meals = db.TableChecks.Where(c => c.Billing == TableCheckBilling.Room && c.ClosedAtUtc != null && c.Reservation!.BookingId == b.Id).Sum(c => (decimal?)c.Total) ?? 0m
                }).ToListAsync(ct);

            accounts.AddRange(stays.Select(s => new InvoiceAccount(InvoiceSource.Stay, s.Booking.Id, NameOf($"{s.First} {s.Last}"),
                InvoicingTexts.Get("UiFromStay", s.Booking.BookingCode, s.Unit), s.Booking.CheckOut, s.Booking.Currency.Trim(),
                InvoiceCharges.ForStay(s.Booking, s.Meals, billing.Rates, billing.LodgingTaxIncluded && !billing.Platforms[s.Booking.Source].CoversLodgingTax ? billing.Rates.LodgingTax : 0m,
                    billing.Platforms[s.Booking.Source].Resells))
            {
                Email = s.Email.Trim(), WhatsApp = InputSanitizer.PhoneForWhatsApp(s.Phone, PhoneCountries.Find(s.PhoneCountry)), Place = s.Unit, StartsOn = s.Booking.CheckIn
            }).Where(a => a.Charges.Count > 0));
        }

        if (only is null or { Source: InvoiceSource.Table })
        {
            var tables = await (
                from c in db.TableChecks.AsNoTracking()
                join t in db.RestaurantReservations.AsNoTracking() on c.RestaurantReservationId equals t.Id
                join r in db.Restaurants.IgnoreQueryFilters().AsNoTracking() on t.RestaurantId equals r.Id
                join p in db.Payments.AsNoTracking() on c.PaymentId equals p.Id
                where c.ClosedAtUtc != null && c.Total > 0m && c.Billing != TableCheckBilling.Room
                    && (id == null ? c.ClosedAtUtc >= since : c.Id == id)
                    && !db.Payments.Any(x => x.RefundsPaymentId == p.Id && x.Status == PaymentStatus.Succeeded)
                    && !db.Invoices.Any(i => i.TableCheckId == c.Id && (i.Status == InvoiceStatus.Prepared || i.CancelReason == CancelReason.NotDone))
                    && !db.InvoiceLines.Any(l => l.TableCheckId == c.Id && (l.Invoice!.Status == InvoiceStatus.Prepared || l.Invoice.CancelReason == CancelReason.NotDone))
                select new { c.Id, c.Code, c.Total, c.ClosedAtUtc, p.Currency, t.GuestName, t.GuestEmail, t.GuestPhone, Venue = r.Name }).ToListAsync(ct);

            accounts.AddRange(tables.Select(t => new InvoiceAccount(InvoiceSource.Table, t.Id, NameOf(t.GuestName),
                InvoicingTexts.Get("UiFromTable", t.Venue, t.Code), DateOnly.FromDateTime(BillingRows.Local(t.ClosedAtUtc!.Value)),
                t.Currency.Trim(), [new InvoiceCharge(ChargeKind.Restaurant, InvoicingTexts.Get("UiChargeRestaurant"), t.Total)])
            {
                Email = t.GuestEmail?.Trim() ?? "", WhatsApp = InputSanitizer.PhoneForWhatsApp(t.GuestPhone), Place = t.Venue
            }));
        }

        if (only is null or { Source: InvoiceSource.Event or InvoiceSource.EventPayment })
            accounts.AddRange(await EventsAsync(db, billing, since, only, ct));

        var receipts = await InvoicePayments.ListAsync(db, [.. accounts.Select(a => a.Ref)], null, ct);
        return [.. accounts.Select(a => a with { Receipts = [.. receipts[a.Ref]] }).OrderByDescending(a => a.ClosedOn).ThenBy(a => a.Label, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Los eventos confirmados, como el negocio los factura. El que empezó pago por pago sigue así aunque cambie el ajuste.
    /// </summary>
    private static async Task<IReadOnlyList<InvoiceAccount>> EventsAsync(AppDbContext db, BillingProfile billing, DateTime since, InvoiceRef? only, CancellationToken ct)
    {
        if (billing.Events == EventInvoicing.Never)
            return [];

        var today = DateOnly.FromDateTime(DateTime.Now);
        var paid = db.Payments.AsNoTracking().Where(p => p.InquiryId != null && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded));
        var candidates = only is { } one
            ? one.Source == InvoiceSource.Event
                ? db.PrivateEventInquiries.Where(i => i.Id == one.Id)
                : db.PrivateEventInquiries.Where(i => paid.Any(p => p.Id == one.Id && p.InquiryId == i.Id))
            : db.PrivateEventInquiries.Where(i => paid.Any(p => p.InquiryId == i.Id && p.PaidAtUtc >= since));
        var events = await candidates.AsNoTracking().Where(i => i.Status == InquiryStatus.Confirmed)
            .Select(i => new { i.Id, i.Title, i.ClientName, i.ClientEmail, i.ClientPhone, i.DesiredDate, i.VenueFee, i.TaxRatePercent, Lodging = i.Units.Sum(u => (decimal?)u.StayAmount) ?? 0m }).ToListAsync(ct);
        if (events.Count == 0)
            return [];

        var ids = events.Select(e => e.Id).ToList();
        var payments = await paid.Where(p => ids.Contains(p.InquiryId!.Value))
            .Select(p => new { p.Id, InquiryId = p.InquiryId!.Value, p.PaymentType, p.Amount, p.Currency, p.PaidAtUtc, p.RefundsPaymentId }).ToListAsync(ct);
        var taken = await db.Invoices.Where(i => i.InquiryId != null && ids.Contains(i.InquiryId.Value) && (i.Status == InvoiceStatus.Prepared || i.CancelReason == CancelReason.NotDone))
            .Select(i => new { InquiryId = i.InquiryId!.Value, i.PaymentId })
            .Concat(db.InvoiceLines.Where(l => l.InquiryId != null && ids.Contains(l.InquiryId.Value) && (l.Invoice!.Status == InvoiceStatus.Prepared || l.Invoice.CancelReason == CancelReason.NotDone))
                .Select(l => new { InquiryId = l.InquiryId!.Value, l.PaymentId })).ToListAsync(ct);

        List<InvoiceAccount> accounts = [];
        foreach (var e in events)
        {
            var own = payments.Where(p => p.InquiryId == e.Id).OrderBy(p => p.PaidAtUtc).ToList();
            var used = taken.Where(t => t.InquiryId == e.Id).Select(t => t.PaymentId).ToList();
            if (own.Count == 0 || used.Contains(null))
                continue;

            var net = e.VenueFee + e.Lodging;
            var total = net + InquiryRow.TaxesOn(net, e.TaxRatePercent);
            var label = InvoicingTexts.Get("UiFromEvent", e.Title);

            if (billing.Events == EventInvoicing.PerPayment || used.Count > 0)
            {
                accounts.AddRange(own.Where(p => p.PaymentType != PaymentType.Refund && !used.Contains(p.Id) && own.All(r => r.RefundsPaymentId != p.Id)
                        && (only is null ? p.PaidAtUtc >= since : p.Id == only.Value.Id))
                    .Select(p => new InvoiceAccount(InvoiceSource.EventPayment, p.Id, NameOf(e.ClientName),
                        InvoicingTexts.Get("UiFromEventPayment", e.Title), DateOnly.FromDateTime(BillingRows.Local(p.PaidAtUtc)), p.Currency.Trim(),
                        InvoiceCharges.ForEvent(p.Amount, net, e.Lodging, e.TaxRatePercent, billing)) { InquiryId = e.Id, Email = e.ClientEmail.Trim(), WhatsApp = InputSanitizer.PhoneForWhatsApp(e.ClientPhone), Place = e.Title }));
                continue;
            }

            if (only?.Source == InvoiceSource.EventPayment || total <= 0m || e.DesiredDate > today
                || own.Sum(p => p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount) < total)
                continue;

            var last = DateOnly.FromDateTime(BillingRows.Local(own[^1].PaidAtUtc));
            accounts.Add(new InvoiceAccount(InvoiceSource.Event, e.Id, NameOf(e.ClientName), label, last > e.DesiredDate ? last : e.DesiredDate,
                own[0].Currency.Trim(), InvoiceCharges.ForEvent(total, net, e.Lodging, e.TaxRatePercent, billing)) { Email = e.ClientEmail.Trim(), WhatsApp = InputSanitizer.PhoneForWhatsApp(e.ClientPhone), Place = e.Title });
        }

        return accounts;
    }

    private static string NameOf(string? name) => string.IsNullOrWhiteSpace(name) ? InvoicingTexts.Get("UiNoName") : name.Trim();
}
