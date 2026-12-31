using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Requests.Services;

/// <summary>
/// Lo que hace el cliente: escribir sus datos desde el enlace o desde el portal. Aquí no hay sesión del panel, así que cada consulta dice de qué propiedad es.
/// </summary>
public sealed class CustomerDataService(IDbContextFactory<AppDbContext> dbFactory, IInvoicingCountries countries, IStaffAlerts alerts)
{
    /// <summary>El aviso al equipo cuando un cliente manda sus datos.</summary>
    public const string ReceivedEvent = "invoicing.customer_data";

    /// <summary>Lo que enseña un enlace, o <c>null</c> si no existe o se anuló.</summary>
    public async Task<LinkView?> OpenAsync(string? token, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await FindAsync(db, token, ct) is not { } row)
            return null;

        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == row.PropertyId)
            .Select(p => new { p.Name, p.WhatsAppEnabled, p.WhatsAppNumber }).FirstAsync(ct);
        var view = new LinkView(row.PropertyId, property.Name, property is { WhatsAppEnabled: true, WhatsAppNumber: { Length: >= 8 } number } ? number : null, null);
        var billing = await BillingRows.BillingAsync(db, countries, row.PropertyId, ct);
        return billing.IsReady && await IsOpenAsync(db, row, ct)
            ? view with
            {
                Form = new CustomerForm(billing.Rules!, billing.Issuer, billing.Country), Place = row.Place, StartsOn = row.StartsOn, EndsOn = row.EndsOn,
                Total = row.TotalAmount ?? 0m, Currency = row.Currency, IsSent = row.ReceivedAtUtc is not null
            }
            : view;
    }

    /// <summary>Guarda los datos que se escribieron en el enlace.</summary>
    public async Task SendAsync(string token, InvoiceCustomer customer, string email, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var account = await FindAsync(db, token, ct) is { } seen ? CustomerDataRows.RefOf(seen) : throw Refused("ErrDataExpired");
        db.ChangeTracker.Clear();
        await using var turn = await DbLocks.BeginAsync(db, CustomerDataRows.OwnerLock(account), ct);
        if (await FindAsync(db, token, ct) is not { } row || !await IsOpenAsync(db, row, ct))
            throw Refused("ErrDataExpired");

        var billing = await BillingRows.ReadyBillingAsync(db, countries, row.PropertyId, ct);
        var first = row.ReceivedAtUtc is null;
        CustomerDataRows.Write(row, billing, customer, email, InvoiceDataOrigin.Link, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        if (first)
            await TellAsync(row, row.Place, ct);
    }

    /// <summary>La factura de una estancia en curso, o <c>null</c> si el negocio todavía no factura. Quien llama ya comprobó la sesión del huésped.</summary>
    internal async Task<StayInvoice?> OfStayAsync(Guid propertyId, Guid bookingId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var billing = await BillingRows.BillingAsync(db, countries, propertyId, ct);
        if (!billing.IsReady || await StayAsync(db, propertyId, bookingId, ct) is not { } stay)
            return null;

        var row = await RowOfStay(db, propertyId, bookingId).AsNoTracking().FirstOrDefaultAsync(ct);
        return new StayInvoice(new CustomerForm(billing.Rules!, billing.Issuer, billing.Country, stay.Name, stay.Email))
        {
            Sent = row is { ReceivedAtUtc: not null } ? new SentData(row.Name, TaxIdMask.Tail(row.TaxId), row.Email) : null,
            Past = await PastCustomers.FindAsync(db, billing, propertyId, stay.Email, stay.Name, ct) is { } past
                ? new SentData(past.Customer.Name ?? "", TaxIdMask.Tail(past.Customer.TaxId), stay.Email) : null
        };
    }

    /// <summary>Guarda los datos de una estancia en curso. Sin <paramref name="customer"/>, los de su última factura.</summary>
    internal async Task SendForStayAsync(Guid propertyId, Guid bookingId, InvoiceCustomer? customer, string? email, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, CustomerDataRows.OwnerLock(new InvoiceRef(InvoiceSource.Stay, bookingId)), ct);
        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        var stay = await StayAsync(db, propertyId, bookingId, ct) ?? throw Refused("ErrDataExpired");
        customer ??= (await PastCustomers.FindAsync(db, billing, propertyId, stay.Email, stay.Name, ct))?.Customer ?? throw Refused("ErrDataPast");

        var row = await RowOfStay(db, propertyId, bookingId).FirstOrDefaultAsync(ct);
        if (row is null)
            db.InvoiceCustomerData.Add(row = new E.InvoiceCustomerData { Id = Guid.CreateVersion7(), PropertyId = propertyId, BookingId = bookingId, Currency = stay.Currency });

        var first = row.ReceivedAtUtc is null;
        (row.Place, row.StartsOn, row.EndsOn) = (stay.Unit, stay.CheckIn, stay.CheckOut);
        CustomerDataRows.Write(row, billing, customer, email ?? stay.Email, InvoiceDataOrigin.Portal, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        if (first)
            await TellAsync(row, stay.Unit, ct);
    }

    private sealed record Stay(string Name, string Email, string Unit, DateOnly CheckIn, DateOnly CheckOut, string Currency);

    private static async Task<Stay?> StayAsync(AppDbContext db, Guid propertyId, Guid bookingId, CancellationToken ct) =>
        await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.Id == bookingId && b.PropertyId == propertyId && b.Status == BookingStatus.CheckedIn)
            .Select(b => new Stay(b.Guest == null ? "" : (b.Guest.FirstName + " " + b.Guest.LastName).Trim(), b.Guest == null ? "" : b.Guest.Email.Trim(),
                b.Unit == null ? "" : b.Unit.Name, b.CheckIn, b.CheckOut, b.Currency))
            .FirstOrDefaultAsync(ct);

    private static IQueryable<E.InvoiceCustomerData> RowOfStay(AppDbContext db, Guid propertyId, Guid bookingId) =>
        db.InvoiceCustomerData.IgnoreQueryFilters().Where(r => r.PropertyId == propertyId && r.BookingId == bookingId);

    private static async Task<E.InvoiceCustomerData?> FindAsync(AppDbContext db, string? token, CancellationToken ct) =>
        CustomerDataRows.IsToken(token) ? await db.InvoiceCustomerData.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.LinkToken == token, ct) : null;

    /// <summary>Un enlace sirve hasta su plazo o hasta que sale la factura.</summary>
    private static async Task<bool> IsOpenAsync(AppDbContext db, E.InvoiceCustomerData row, CancellationToken ct) =>
        row.LinkExpiresAtUtc > DateTime.UtcNow && !await CustomerDataRows.IsInvoicedAsync(db, row.PropertyId, CustomerDataRows.RefOf(row), ct);

    private Task TellAsync(E.InvoiceCustomerData row, string place, CancellationToken ct) => alerts.RaiseAsync(row.PropertyId,
        new StaffAlert(ReceivedEvent, $"Datos para factura · {place}", $"El cliente de {place} ya mandó sus datos fiscales. Están en Facturas.", null, row.Id,
            new { place, origin = row.Origin == InvoiceDataOrigin.Portal ? "portal" : "link" }), ct);
}
