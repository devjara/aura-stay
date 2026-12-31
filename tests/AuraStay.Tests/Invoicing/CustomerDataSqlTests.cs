using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Requests.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Invoicing;

/// <summary>El enlace para que el cliente escriba sus datos fiscales, contra SQL Server.</summary>
public sealed partial class InvoiceServiceSqlTests
{
    private static readonly InvoiceCustomer Company = new() { Kind = PartyKind.Company, Residence = "MX", TaxId = "ure-180429 tm6", Name = "Universidad Ejemplo", Regime = "601", PostalCode = "86991" };

    private readonly RecordedStaffAlerts _alerts = new();

    private InvoiceRef Stay => new(InvoiceSource.Stay, _booking);

    [Fact]
    public async Task The_customer_fills_the_link_and_the_team_is_told_once()
    {
        var token = await LinkAsync();
        var view = (await Customers().OpenAsync(token))!;
        Assert.Equal((4640m, false, ""), (view.Total, view.IsSent, view.Form!.Name));
        Assert.Equal(token, (await AccountAsync()).Request!.Link!.Token);

        await Customers().SendAsync(token, Company, " Facturas@Ejemplo.mx ");
        await Customers().SendAsync(token, Company with { PostalCode = "86990" }, "facturas@ejemplo.mx");

        var received = (await AccountAsync()).Request!.Received!;
        Assert.Equal(("URE180429TM6", "86990", InvoiceDataOrigin.Link), (received.Customer.TaxId, received.Customer.PostalCode, received.Origin));
        Assert.Equal("facturas@ejemplo.mx", received.Email, ignoreCase: true);
        Assert.Equal(CustomerDataService.ReceivedEvent, Assert.Single(_alerts.Raised).EventKey);
        Assert.DoesNotContain("URE", _alerts.Raised[0].Message);
        Assert.True((await Customers().OpenAsync(token))!.IsSent);
    }

    /// <summary>Sin RFC la factura sale a «Público en general», y quien usa el enlace la quiere a su nombre.</summary>
    [Theory]
    [InlineData("", "86991", "a@b.mx", "MX")]
    [InlineData("URE180429", "86991", "a@b.mx", "MX")]
    [InlineData("XAXX010101000", "86991", "a@b.mx", "MX")]
    [InlineData("URE180429TM6", "", "a@b.mx", "MX")]
    [InlineData("URE180429TM6", "86991", "", "MX")]
    [InlineData("URE180429TM6", "86991", "a@b.mx", "ZZ")]
    public async Task Incomplete_data_is_not_saved(string taxId, string postalCode, string email, string residence)
    {
        var token = await LinkAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Customers().SendAsync(token, Company with { TaxId = taxId, PostalCode = postalCode, Residence = residence }, email));
        Assert.Null((await AccountAsync()).Request!.Received);
    }

    [Fact]
    public async Task Someone_living_abroad_leaves_only_a_document()
    {
        var token = await LinkAsync();
        await Customers().SendAsync(token, Abroad, "a@b.mx");
        var customer = (await AccountAsync()).Request!.Received!.Customer;
        Assert.Equal(("BR", "X1234567", "", ""), (customer.Residence, customer.TaxId, customer.Regime, customer.PostalCode));
    }

    /// <summary>Al salir la factura el enlace se cierra, y al descartarla vuelve a servir.</summary>
    [Fact]
    public async Task The_link_closes_when_the_account_is_invoiced()
    {
        var token = await LinkAsync();
        var saved = await Service().PrepareAsync(await DraftAsync());

        Assert.Null((await Customers().OpenAsync(token))!.Form);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Customers().SendAsync(token, Company, "a@b.mx"));

        await Service().DiscardAsync(saved.Id);
        Assert.NotNull((await Customers().OpenAsync(token))!.Form);
    }

    [Fact]
    public async Task An_expired_link_shows_nothing_of_the_account()
    {
        var token = await LinkAsync();
        await using (var db = database.CreateContext())
            await db.InvoiceCustomerData.IgnoreQueryFilters().Where(r => r.LinkToken == token).ExecuteUpdateAsync(s => s.SetProperty(r => r.LinkExpiresAtUtc, DateTime.UtcNow.AddMinutes(-1)));

        var view = (await Customers().OpenAsync(token))!;
        Assert.Equal((null, "", 0m), (view.Form, view.Place, view.Total));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Customers().SendAsync(token, Company, "a@b.mx"));
        Assert.Null((await AccountAsync()).Request);
    }

    /// <summary>Anular apaga el enlace y conserva lo que el cliente ya mandó.</summary>
    [Fact]
    public async Task Cancelling_the_link_keeps_the_data_already_sent()
    {
        var token = await LinkAsync();
        await Requests().CancelAsync(Stay);
        Assert.Null(await Customers().OpenAsync(token));
        Assert.Null((await AccountAsync()).Request);

        token = await LinkAsync();
        await Customers().SendAsync(token, Company, "a@b.mx");
        await Requests().CancelAsync(Stay);
        Assert.Null(await Customers().OpenAsync(token));
        Assert.NotNull((await AccountAsync()).Request!.Received);
    }

    [Fact]
    public async Task A_new_link_replaces_the_previous_one()
    {
        var (first, second) = (await LinkAsync(), await LinkAsync());
        Assert.Null(await Customers().OpenAsync(first));
        Assert.NotNull(await Customers().OpenAsync(second));
    }

    /// <summary>Las mayúsculas cuentan: con la intercalación de la base, dos enlaces distintos serían el mismo.</summary>
    [Fact]
    public async Task A_made_up_link_opens_nothing()
    {
        var token = await LinkAsync();
        var swapped = string.Concat(token.Select(c => char.IsUpper(c) ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c)));
        foreach (var made in new[] { null, "", "x", CustomerDataRows.NewToken(), swapped })
            Assert.Null(await Customers().OpenAsync(made));
    }

    [Fact]
    public async Task Without_a_session_nobody_sends_or_cancels_links()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Requests(false).SendAsync(Stay, CustomerDataRows.NewToken(), InvoiceLinkChannel.Copied));
        await Assert.ThrowsAnyAsync<Exception>(() => Requests(false).CancelAsync(Stay));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Requests().SendAsync(Stay, "corto", InvoiceLinkChannel.Copied));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Requests().SendAsync(Stay, CustomerDataRows.NewToken(), InvoiceLinkChannel.Email));
        Assert.Null((await AccountAsync()).Request);
    }

    [Fact]
    public async Task The_link_goes_by_email_to_the_address_of_the_account()
    {
        var (guest, mail) = (Guid.CreateVersion7(), $"{Guid.NewGuid():N}@example.com");
        await using var db = database.CreateContext();
        db.Guests.Add(new E.Guest { Id = guest, PropertyId = SeedIds.Property, FirstName = "Laura", LastName = "Soto", Email = mail, CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        await ChangeStayAsync(b => b.GuestId = guest);
        try
        {
            var token = CustomerDataRows.NewToken();
            await Requests().SendAsync(Stay, token, InvoiceLinkChannel.Email);
            var sent = await db.EmailMessages.IgnoreQueryFilters().AsNoTracking().SingleAsync(m => m.ToAddress == mail);
            Assert.Equal(EmailTemplates.InvoiceDataKind, sent.Kind);
            Assert.Contains($"https://panel.test/invoice-data/{token}", sent.HtmlBody);
        }
        finally
        {
            await db.EmailMessages.IgnoreQueryFilters().Where(m => m.ToAddress == mail).ExecuteDeleteAsync();
            await ChangeStayAsync(b => b.GuestId = null);
            await db.Guests.IgnoreQueryFilters().Where(g => g.Id == guest).ExecuteDeleteAsync();
        }
    }

    /// <summary>Quien mandó sus datos y sigue hospedado, o debe, se ve en Facturas sin poder facturarse.</summary>
    [Fact]
    public async Task Whoever_still_stays_or_owes_is_listed_apart()
    {
        await Customers().SendAsync(await LinkAsync(), Company, "a@b.mx");
        await ChangeStayAsync(b => b.PaidAmount = 640m);
        var board = await Service().BoardAsync();
        var owes = Assert.Single(board.Guests, g => g.BookingId == _booking);
        Assert.Equal((false, 4000m), (owes.IsStaying, owes.Balance));
        Assert.DoesNotContain(board.Accounts, a => a.Id == _booking);

        await ChangeStayAsync(b => b.Status = BookingStatus.CheckedIn);
        Assert.True(Assert.Single((await Service().BoardAsync()).Guests, g => g.BookingId == _booking).IsStaying);
    }

    [Theory]
    [InlineData("2027-02-14", "2027-02-14", "2027-02-28")]
    [InlineData("2027-01-10", "2027-02-14", "2027-02-28")]
    [InlineData("2027-03-02", "2027-02-27", "2027-03-31")]
    [InlineData("2027-02-28", "2027-02-28", "2027-03-03")]
    public void A_link_lasts_to_the_end_of_the_month_and_never_less_than_three_days(string closedOn, string today, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), CustomerDataRows.LastDay(DateOnly.Parse(closedOn), DateOnly.Parse(today)));

    private async Task<string> LinkAsync()
    {
        var token = CustomerDataRows.NewToken();
        await Requests().SendAsync(Stay, token, InvoiceLinkChannel.Copied);
        return token;
    }

    private async Task<InvoiceAccount> AccountAsync() => (await Service().BoardAsync()).Accounts.Single(a => a.Id == _booking);

    private CustomerDataService Customers() => new(new AnonymousContextFactory(database), _countries, _alerts);

    private CustomerRequestService Requests(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries,
        new EmailOutbox(new SqlContextFactory(database), Options.Create(new EmailOptions { PublicBaseUrl = "https://panel.test" }), TimeProvider.System, NullLogger<EmailOutbox>.Instance));
}
