using AuraStay.Invoicing.Countries;
using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Requests.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Services;

/// <summary>Pedir la factura desde el portal contra SQL Server.</summary>
public sealed partial class GuestPortalPinSqlTests
{
    private static readonly InvoiceCustomer Billed = new() { Residence = "MX", TaxId = "CACX7605101P8", Name = "Xochilt Casas Chavez", Regime = "605", PostalCode = "36257" };

    [Fact]
    public async Task A_guest_leaves_the_invoice_data_and_sees_only_the_end_of_the_tax_id() => await WithInvoicesAsync(async (invoices, session, _, alerts) =>
    {
        Assert.Null((await invoices.GetAsync(session))!.Sent);
        await invoices.SendAsync(session, Billed, "xochilt@ejemplo.mx");
        await invoices.SendAsync(session, Billed with { PostalCode = "36258" }, "xochilt@ejemplo.mx");

        var sent = (await invoices.GetAsync(session))!.Sent!;
        Assert.Equal(("XOCHILT CASAS CHAVEZ", "1P8"), (sent.Name.ToUpperInvariant(), sent.TaxIdTail));
        Assert.Single(alerts.Raised);
        await using var db = database.CreateContext();
        Assert.Equal("36258", (await db.InvoiceCustomerData.IgnoreQueryFilters().SingleAsync(r => r.BookingId == session.BookingId)).PostalCode);
    });

    [Fact]
    public async Task Without_a_previous_invoice_there_is_nothing_to_reuse() => await WithInvoicesAsync(async (invoices, session, _, _) =>
    {
        Assert.Null((await invoices.GetAsync(session))!.Past);
        await Assert.ThrowsAsync<InvalidOperationException>(() => invoices.SendAsync(session, null, null));
    });

    /// <summary>El huésped que vuelve elige sus datos de antes: el servidor los copia y al navegador solo le llega el final.</summary>
    [Fact]
    public async Task A_returning_guest_reuses_the_data_of_the_last_invoice() => await WithInvoicesAsync(async (invoices, session, _, _) =>
    {
        var (guest, invoice, mail) = (Guid.CreateVersion7(), Guid.CreateVersion7(), $"{Guid.NewGuid():N}@example.com");
        await using var db = database.CreateContext();
        var before = await db.Bookings.IgnoreQueryFilters().Where(b => b.PropertyId == SeedIds.Property && b.GuestId == null && b.Id != session.BookingId).Select(b => b.Id).FirstOrDefaultAsync();
        if (before == Guid.Empty)
        {
            var row = (E.Booking)db.Entry(await db.Bookings.IgnoreQueryFilters().AsNoTracking().SingleAsync(b => b.Id == session.BookingId)).CurrentValues.ToObject();
            (row.Id, row.RowVersion, row.BookingCode, row.Status) = (before = Guid.CreateVersion7(), null, $"PIN-{Guid.NewGuid():N}"[..20], BookingStatus.Cancelled);
            db.Bookings.Add(row);
        }
        db.Guests.Add(new E.Guest { Id = guest, PropertyId = SeedIds.Property, FirstName = "Laura", LastName = "Soto", Email = mail, CreatedAtUtc = DateTime.UtcNow });
        db.Invoices.Add(new E.Invoice
        {
            Id = invoice, PropertyId = SeedIds.Property, BookingId = before, AccountName = "Laura Soto", AccountLabel = "Prueba", Country = "MX", DocumentName = "CFDI 4.0",
            CustomerKind = PartyKind.Company, CustomerTaxId = "URE180429TM6", CustomerName = "UNIVERSIDAD EJEMPLO", CustomerRegime = "601", CustomerUse = "G03", CustomerPostalCode = "86991",
            NetAmount = 100m, TotalAmount = 100m, CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == before || b.Id == session.BookingId).ExecuteUpdateAsync(s => s.SetProperty(b => b.GuestId, guest));
        try
        {
            var past = (await invoices.GetAsync(session))!.Past!;
            Assert.Equal(("UNIVERSIDAD EJEMPLO", "TM6", mail), (past.Name, past.TaxIdTail, past.Email));

            await invoices.SendAsync(session, null, null);
            var saved = await db.InvoiceCustomerData.IgnoreQueryFilters().AsNoTracking().SingleAsync(r => r.BookingId == session.BookingId);
            Assert.Equal(("URE180429TM6", "601", "86991", mail), (saved.TaxId, saved.Regime, saved.PostalCode, saved.Email));
        }
        finally
        {
            await db.Invoices.IgnoreQueryFilters().Where(i => i.Id == invoice).ExecuteDeleteAsync();
            await db.Bookings.IgnoreQueryFilters().Where(b => b.GuestId == guest).ExecuteUpdateAsync(s => s.SetProperty(b => b.GuestId, (Guid?)null));
            await db.Guests.IgnoreQueryFilters().Where(g => g.Id == guest).ExecuteDeleteAsync();
        }
    });

    [Fact]
    public async Task A_closed_session_neither_reads_nor_sends_invoice_data() => await WithInvoicesAsync(async (invoices, session, clock, _) =>
    {
        clock.Advance(TimeSpan.FromDays(30));
        await Assert.ThrowsAsync<InvalidOperationException>(() => invoices.GetAsync(session));
        await Assert.ThrowsAsync<InvalidOperationException>(() => invoices.SendAsync(session, Billed, "xochilt@ejemplo.mx"));
    });

    /// <summary>Un negocio que todavía no factura no ofrece facturas.</summary>
    [Fact]
    public async Task A_business_without_billing_offers_no_invoice() => await WithInvoicesAsync(async (invoices, session, _, _) =>
    {
        Assert.Null(await invoices.GetAsync(session));
        await Assert.ThrowsAsync<InvalidOperationException>(() => invoices.SendAsync(session, Billed, "xochilt@ejemplo.mx"));
    }, ready: false);

    private Task WithInvoicesAsync(Func<PortalInvoiceService, PortalSession, FakeTimeProvider, RecordedStaffAlerts, Task> body, bool ready = true) => WithStayAsync(async stay =>
    {
        await using var db = database.CreateContext();
        if (ready)
        {
            db.PropertyBilling.Add(new E.PropertyBilling { PropertyId = SeedIds.Property, Country = "MX", TaxId = "EKU9003173C9", LegalName = "ESCUELA KEMPER URGATE", Regime = "601", PostalCode = "42501" });
            await db.SaveChangesAsync();
        }
        try
        {
            var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var portal = Portal(clock);
            var session = await portal.SignInAsync(stay.Unit, await Chat(clock).RegeneratePinAsync(stay.Id));
            var alerts = new RecordedStaffAlerts();
            await body(new(portal, new CustomerDataService(new AnonymousContextFactory(database), InvoicingCountries.BuiltIn, alerts)), session, clock, alerts);
        }
        finally
        {
            await db.InvoiceCustomerData.IgnoreQueryFilters().Where(r => r.BookingId == stay.Id).ExecuteDeleteAsync();
            await db.PropertyBilling.IgnoreQueryFilters().Where(b => b.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        }
    });
}
