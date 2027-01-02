using System.Security.Claims;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Countries;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Invoicing;

/// <summary>
/// De una cuenta pagada a su factura de prueba, contra SQL Server.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed partial class InvoiceServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly InvoiceCustomer Abroad = new() { Residence = "BR", TaxId = "X1234567", Name = "Huésped de Brasil" };

    private IInvoicingCountries _countries = InvoicingCountries.BuiltIn;
    private readonly List<Guid> _paid = [];
    private Guid _booking;

    public async Task InitializeAsync()
    {
        _booking = (await TestStays.CheckedInAsync(database, BookingStatus.CheckedOut)).Id;
        await ChangeStayAsync(b => (b.SubtotalAmount, b.TaxAmount, b.TotalAmount, b.PaidAmount) = (4000m, 640m, 4640m, 4640m));
        await PayAsync(_booking, 4640m, PaymentProvider.Transfer);
        await Billing().SaveAsync(new BillingProfile("MX", "eku-900317 3c9", " Escuela Kemper Urgate ", "601", "42501", new InvoiceRates(0m, 0m)));
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.InvoiceCancellations.IgnoreQueryFilters().Where(c => c.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.Invoices.IgnoreQueryFilters().Where(i => i.PropertyId == SeedIds.Property).ExecuteUpdateAsync(s => s.SetProperty(i => i.OriginalInvoiceId, i => i.Type == InvoiceType.CreditNote ? i.OriginalInvoiceId : null));
        await db.Invoices.IgnoreQueryFilters().Where(i => i.PropertyId == SeedIds.Property && i.Type == InvoiceType.CreditNote).ExecuteDeleteAsync();
        await db.Invoices.IgnoreQueryFilters().Where(i => i.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.InvoiceCustomerData.IgnoreQueryFilters().Where(r => r.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.BookingId == _booking && p.RefundsPaymentId != null).ExecuteDeleteAsync();
        await db.Payments.IgnoreQueryFilters().Where(p => p.BookingId == _booking || _paid.Contains(p.Id)).ExecuteDeleteAsync();
        await db.InvoiceAddendas.IgnoreQueryFilters().Where(a => a.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await db.PropertyBilling.IgnoreQueryFilters().Where(b => b.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
        await TestStays.RetireAsync(database);
    }

    [Fact]
    public async Task Billing_is_saved_clean_and_keeps_the_rates_of_the_property()
    {
        var billing = await Billing().GetAsync();

        Assert.Equal(("EKU9003173C9", "ESCUELA KEMPER URGATE", 16m, true), (billing.TaxId, billing.Name, billing.Rates.Vat, billing.IsReady));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().SaveAsync(billing with { TaxId = "EKU" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().SaveAsync(billing with { Country = "ZZ" }));
        Assert.Equal(billing, await Billing().GetAsync());
    }

    /// <summary>
    /// Un país sin reglas se puede elegir y no factura nada. Al volver, los datos siguen ahí.
    /// </summary>
    [Fact]
    public async Task A_country_without_rules_is_saved_and_invoices_nothing()
    {
        var billing = await Billing().GetAsync();
        var saved = await Service().PrepareAsync(await DraftAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().SaveAsync(billing with { Country = "UY" }));
        await Service().DiscardAsync(saved.Id);

        await Billing().SaveAsync(billing with { Country = "UY", TaxId = "" });
        var board = await Service().BoardAsync();
        Assert.Equal(("UY", false), (board.Billing.Country, board.Billing.IsReady));
        Assert.Contains(board.Accounts, a => a.Id == _booking);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await Service().PrepareAsync(await DraftAsync()));

        await Billing().SaveAsync(board.Billing with { Country = "MX" });
        Assert.Equal(billing with { HasInvoices = true }, await Billing().GetAsync());
    }

    /// <summary>
    /// Un país empezado tiene identificador y catálogos, pero no reglas de factura: se guarda y no prepara nada.
    /// </summary>
    [Fact]
    public async Task A_started_country_invoices_nothing()
    {
        _countries = new InvoicingCountries(new MexicoInvoicing(), new Neighbor(null));
        var draft = Billing().In(await Billing().GetAsync(), "UY");
        Assert.Null(draft.Rules);

        await Billing().SaveAsync(draft);
        Assert.Equal(("UY", false), ((await Billing().GetAsync()).Country, (await Billing().GetAsync()).IsReady));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await Service().PrepareAsync(await DraftAsync()));
    }

    /// <summary>
    /// Un país que separa la cuenta y no tiene sello, global ni adendas funciona sin tocar los servicios.
    /// </summary>
    [Fact]
    public async Task A_country_with_other_pieces_needs_no_change_in_the_services()
    {
        _countries = new InvoicingCountries(new MexicoInvoicing(), new Neighbor(new TwoDocuments()));
        await Billing().SaveAsync(Billing().In(await Billing().GetAsync(), "UY"));

        var saved = await Service().PrepareAsync(await DraftAsync());
        var board = await Service().BoardAsync();
        var together = board.Together(board.Invoices.Single(i => i.Id == saved.Id));
        Assert.Equal((2, 4640m, "UY"), (together.Count, together.Sum(i => i.Document.Total), saved.Country));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().CheckSealAsync([1], [1], "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Addendas().SaveAsync(new Addenda(Guid.CreateVersion7(), "URE180429TM6", "Universidad", [new("Orden", null)])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareGlobalAsync(new GlobalDraft(Guid.CreateVersion7(), InvoicePeriod.Month, DateOnly.FromDateTime(DateTime.Today), [], 0m)));
        await Service().DiscardAsync(saved.Id);
    }

    /// <summary>
    /// La empresa que pide datos no se factura sin ellos, y la factura los conserva aunque después cambien.
    /// </summary>
    [Fact]
    public async Task A_company_is_not_invoiced_without_the_data_it_asks_for()
    {
        var company = new InvoiceCustomer { Kind = PartyKind.Company, Residence = "MX", TaxId = "ure-180429 tm6", Name = "Universidad Robotica Española", Regime = "601", PostalCode = "86991" };
        var addenda = new Addenda(Guid.CreateVersion7(), "URE180429TM6", "Universidad", [new("Orden de compra", null), new("Proveedor", "00871")]);
        await Addendas().SaveAsync(addenda);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Addendas().SaveAsync(addenda with { Id = Guid.CreateVersion7() }));

        var draft = await DraftAsync() with { Customer = company };
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(draft));
        Assert.Contains("Orden de compra", error.Message);

        var saved = await Service().PrepareAsync(draft with { Customer = company with { Extras = [new("Orden de compra", " OC-1 "), new("Proveedor", "otro")] } });
        Assert.Equal([new("Orden de compra", "OC-1"), new("Proveedor", "00871")], saved.Extras);
        Assert.Equal(4640m, saved.Document.Total);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, company));
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, company with { Extras = [new("Orden de compra", "OC-2")] });
        await Addendas().RemoveAsync(addenda.Id);

        var board = await Service().BoardAsync();
        Assert.Empty(board.Addendas);
        Assert.Equal("OC-2", board.Invoices.Single(i => i.Id == again.Id).Extras[0].Value);
        await Service().DiscardAsync(again.Id);
        Assert.Empty((await Service().PrepareAsync(draft with { Command = Guid.CreateVersion7() })).Extras);
    }

    [Theory]
    [InlineData("XAXX010101000", "Universidad", "Orden", "1")]
    [InlineData("URE180429TM6", " ", "Orden", "1")]
    [InlineData("URE180429TM6", "Universidad", " ", "1")]
    [InlineData("URE180429TM6", "Universidad", "proveedor", "1")]
    public async Task An_incomplete_addenda_is_not_saved(string taxId, string name, string label, string value)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Addendas().SaveAsync(new Addenda(Guid.CreateVersion7(), taxId, name, [new("Proveedor", "1"), new(label, value)])));
        Assert.Empty(await Addendas().ListAsync());
    }

    /// <summary>En la pantalla no se elige: un valor vacío quiere decir que se pregunta cada vez.</summary>
    [Fact]
    public async Task An_empty_value_is_asked_on_every_invoice()
    {
        await Addendas().SaveAsync(new Addenda(Guid.CreateVersion7(), "URE180429TM6", "Universidad", [new("Orden", "  "), new("Proveedor", " 1 ")]));
        Assert.Equal([null, "1"], Assert.Single(await Addendas().ListAsync()).Fields.Select(f => f.Value));
    }

    /// <summary>
    /// Hay países que separan una cuenta en varios documentos: se ven, se descartan y se cancelan juntos.
    /// </summary>
    [Fact]
    public async Task The_documents_of_an_account_go_together()
    {
        async Task<Guid> SecondAsync(Guid first)
        {
            await using var db = database.CreateContext();
            var copy = await db.Invoices.IgnoreQueryFilters().AsNoTracking().Include(i => i.Lines).SingleAsync(i => i.Id == first);
            (copy.Id, copy.Part) = (Guid.CreateVersion7(), 2);
            foreach (var line in copy.Lines)
                (line.InvoiceId, line.Invoice) = (copy.Id, copy);
            db.Invoices.Add(copy);
            await db.SaveChangesAsync();
            return copy.Id;
        }

        var saved = await Service().PrepareAsync(await DraftAsync());
        var second = await SecondAsync(saved.Id);
        await Assert.ThrowsAsync<DbUpdateException>(() => SecondAsync(saved.Id));

        var board = await Service().BoardAsync();
        Assert.Equal(new[] { saved.Id, second }.Order(), board.Together(board.Invoices.Single(i => i.Id == second)).Select(i => i.Id).Order());
        await Service().DiscardAsync(second);
        Assert.Empty((await Service().BoardAsync()).Prepared);

        saved = await Service().PrepareAsync(await DraftAsync());
        second = await SecondAsync(saved.Id);
        var fixedOne = await Corrections().ReplaceAsync(Guid.CreateVersion7(), second, Abroad with { Name = "Nombre Corregido" });
        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);

        board = await Service().BoardAsync();
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)CancelReason.Duplicate), Of(board, fixedOne.Id));
        Assert.Contains(board.Accounts, a => a.Id == _booking);
    }

    [Fact]
    public async Task A_paid_stay_is_invoiced_once_even_with_many_clicks()
    {
        var draft = await DraftAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => Service().PrepareAsync(draft))));

        Assert.All(results, r => Assert.Equal(draft.Command, r.Id));
        Assert.Equal((4000m, 640m, 4640m), (results[0].Document.Net, results[0].Document.Vat, results[0].Document.Total));
        Assert.Equal(("XEXX010101000", "BR", "X1234567"),
            (results[0].Document.Recipient.TaxId, results[0].Document.Recipient.ForeignCountry, results[0].Document.Recipient.ForeignTaxId));

        var board = await Service().BoardAsync();
        Assert.DoesNotContain(board.Accounts, a => a.Id == _booking);
        Assert.Single(board.Prepared, i => i.Id == draft.Command);
    }

    [Fact]
    public async Task Two_people_cannot_invoice_the_same_account()
    {
        var draft = await DraftAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            try { await Service().PrepareAsync(draft with { Command = Guid.CreateVersion7() }); return true; }
            catch (InvalidOperationException) { return false; }
        })));

        Assert.Single(results, saved => saved);
    }

    [Fact]
    public async Task Discarding_gives_the_account_back()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());

        await Service().DiscardAsync(saved.Id);
        await Service().DiscardAsync(saved.Id);

        var board = await Service().BoardAsync();
        Assert.Contains(board.Accounts, a => a.Id == _booking);
        Assert.Equal(InvoiceStatus.Discarded, board.Invoices.Single(i => i.Id == saved.Id).Status);
        Assert.NotEqual(saved.Id, (await Service().PrepareAsync(await DraftAsync())).Id);
    }

    [Fact]
    public async Task An_account_that_changed_or_still_owes_is_not_invoiced()
    {
        var draft = await DraftAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(draft with { Total = 1m }));

        await ChangeStayAsync(b => b.PaidAmount = 4000m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(draft));

        await ChangeStayAsync(b => (b.PaidAmount, b.Status) = (4640m, BookingStatus.CheckedIn));
        Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == _booking);
    }

    [Fact]
    public async Task An_account_in_another_currency_is_not_invoiced()
    {
        await ChangeStayAsync(b => b.Currency = "USD");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () => await Service().PrepareAsync(await DraftAsync()));
        Assert.Contains("USD", error.Message);
    }

    /// <summary>
    /// La mesa cobrada en el restaurante entra; con una devolución deja de ofrecerse.
    /// </summary>
    [Fact]
    public async Task A_paid_table_is_offered_until_it_is_refunded()
    {
        var (table, check, paid) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await using var db = database.CreateContext();
        var venue = await db.Restaurants.IgnoreQueryFilters().FirstAsync(r => r.PropertyId == SeedIds.Property);
        db.RestaurantReservations.Add(new E.RestaurantReservation
        {
            Id = table, RestaurantId = venue.Id, GuestName = "Laura Soto", PartySize = 2,
            ReservationDate = new DateOnly(2031, 5, 5), TimeSlot = new TimeOnly(14, 0), Status = TableStatus.Released, CreatedAtUtc = DateTime.UtcNow
        });
        db.TableChecks.Add(new E.TableCheck
        {
            Id = check, PropertyId = SeedIds.Property, RestaurantReservationId = table, Code = $"T-{check:N}"[..12], Label = "Mesa completa", Total = 580m,
            Billing = TableCheckBilling.Pos, PaymentId = null, CreatedAtUtc = DateTime.UtcNow, ClosedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        db.Payments.Add(Move(paid, PaymentType.Full, null));
        await db.SaveChangesAsync();
        await db.TableChecks.IgnoreQueryFilters().Where(c => c.Id == check).ExecuteUpdateAsync(s => s.SetProperty(c => c.PaymentId, paid));

        try
        {
            var account = (await Service().BoardAsync()).Accounts.Single(a => a.Id == check);
            Assert.Equal((InvoiceSource.Table, 580m, "Laura Soto"), (account.Source, account.Total, account.Name));

            var table6 = new InvoiceDraft(Guid.CreateVersion7(), InvoiceSource.Table, check, 580m, new InvoiceCustomer { Residence = "MX", Name = "Laura Soto" });
            await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(table6));
            var saved = await Service().PrepareAsync(table6 with { Card = CardKind.Debit });
            Assert.Equal((new PaymentTerms("28", "PUE"), CardKind.Debit), (saved.Document.Payment, saved.Card));
            Assert.Equal((500m, 80m, "XAXX010101000"), (saved.Document.Net, saved.Document.Vat, saved.Document.Recipient.TaxId));
            await Service().DiscardAsync(saved.Id);

            db.Payments.Add(Move(Guid.CreateVersion7(), PaymentType.Refund, paid));
            await db.SaveChangesAsync();
            Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == check);
        }
        finally
        {
            await db.Invoices.IgnoreQueryFilters().Where(i => i.TableCheckId == check).ExecuteDeleteAsync();
            await db.TableChecks.IgnoreQueryFilters().Where(c => c.Id == check).ExecuteUpdateAsync(s => s.SetProperty(c => c.PaymentId, (Guid?)null));
            await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == check && p.RefundsPaymentId != null).ExecuteDeleteAsync();
            await db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == check).ExecuteDeleteAsync();
            await db.TableChecks.IgnoreQueryFilters().Where(c => c.Id == check).ExecuteDeleteAsync();
            await db.RestaurantReservations.IgnoreQueryFilters().Where(r => r.Id == table).ExecuteDeleteAsync();
        }

        E.Payment Move(Guid id, PaymentType type, Guid? refunds) => new()
        {
            Id = id, PropertyId = SeedIds.Property, TableCheckId = check, Provider = PaymentProvider.PosTerminal, PaymentType = type, Amount = 580m,
            Currency = "MXN", Status = PaymentStatus.Succeeded, RefundsPaymentId = refunds, PaidAtUtc = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Corregir un dato no cambia los importes, y la cuenta nunca queda con dos facturas vigentes.
    /// </summary>
    [Fact]
    public async Task Replacing_cancels_the_old_one_and_keeps_the_amounts()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        var command = Guid.CreateVersion7();
        var fixedOnes = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => Corrections().ReplaceAsync(command, saved.Id, Abroad with { Name = "Nombre Corregido" }))));

        Assert.All(fixedOnes, i => Assert.Equal((command, "NOMBRE CORREGIDO", 4000m, 640m), (i.Id, i.Document.Recipient.Name, i.Document.Net, i.Document.Vat)));
        var board = await Service().BoardAsync();
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)CancelReason.Replaced), Of(board, saved.Id));
        Assert.Equal(command, Assert.Single(board.Prepared).Id);
        Assert.All(fixedOnes.Append(board.Prepared.Single()), i => Assert.Equal(RelationKind.Replacement, i.Related?.Kind));
        Assert.Null(board.Invoices.Single(i => i.Id == saved.Id).Related);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad));
    }

    /// <summary>
    /// Al corregir se puede cambiar la respuesta sobre la tarjeta, y lo devuelto después no cambia la forma de pago.
    /// </summary>
    [Fact]
    public async Task The_payment_form_follows_the_payments_of_the_account()
    {
        await PayAsync(_booking, 5000m, PaymentProvider.PosTerminal);
        var draft = await DraftAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(draft));
        var saved = await Service().PrepareAsync(draft with { Card = CardKind.Credit });
        Assert.Equal(new PaymentTerms("04", "PUE"), saved.Document.Payment);

        await RefundAsync(null, 4900m, DateTime.UtcNow.AddSeconds(1), _paid[^1]);
        var receipts = await Corrections().ReceiptsAsync(saved.Id, saved.Account!.Value);
        Assert.Equal([(PaymentMeans.Transfer, 4640m), (PaymentMeans.Card, 5000m)], receipts.Select(r => (r.Means, r.Amount)).Order());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad));
        Assert.Equal(InvoiceStatus.Prepared, Of(await Service().BoardAsync(), saved.Id).Item1);
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad, CardKind.Debit);
        Assert.Equal(("28", CardKind.Debit), (again.Document.Payment!.Form, again.Card));

        await Service().DiscardAsync(again.Id);
        Assert.Equal("03", (await Service().PrepareAsync(await DraftAsync())).Document.Payment!.Form);
    }

    /// <summary>Repetida: la cuenta vuelve. Si la venta no se hizo, no vuelve.</summary>
    [Theory]
    [InlineData(CancelReason.Duplicate, true)]
    [InlineData(CancelReason.NotDone, false)]
    public async Task Cancelling_gives_the_account_back_only_if_the_sale_was_real(CancelReason reason, bool offered)
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        await Corrections().CancelAsync(saved.Id, reason);
        await Corrections().CancelAsync(saved.Id, reason);

        var board = await Service().BoardAsync();
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)reason), Of(board, saved.Id));
        Assert.Equal(offered, board.Accounts.Any(a => a.Id == _booking));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CancelAsync(saved.Id, CancelReason.Replaced));
    }

    /// <summary>
    /// Solo cuenta lo devuelto después de facturar, una vez cada reembolso, y con la nota viva la factura no se cancela.
    /// </summary>
    [Fact]
    public async Task A_refund_becomes_one_credit_note()
    {
        await RefundAsync(300m, DateTime.UtcNow.AddDays(-1));
        var first = await Service().PrepareAsync(await DraftAsync());
        var refund = await RefundAsync(1160m, DateTime.UtcNow.AddSeconds(1));
        var saved = await Corrections().ReplaceAsync(Guid.CreateVersion7(), first.Id, Abroad with { Name = "Nombre Corregido" });

        Assert.Equal(refund, Assert.Single(await Corrections().RefundsAsync(saved.Id)).Id);
        var note = await Corrections().CreditAsync(Guid.CreateVersion7(), saved.Id, refund);

        Assert.Equal((InvoiceType.CreditNote, 1000m, 160m, 1160m), (note.Type, note.Document.Net, note.Document.Vat, note.Document.Total));
        Assert.Equal([new InvoiceTax(TaxKind.Vat, 1000m, 16m, 160m)], (await Service().BoardAsync()).Prepared.Single(i => i.Id == note.Id).Document.Taxes);
        Assert.Equal(RelationKind.Credit, note.Related?.Kind);
        Assert.Empty(await Corrections().RefundsAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CreditAsync(Guid.CreateVersion7(), saved.Id, refund));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CancelAsync(saved.Id, CancelReason.Duplicate));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().DiscardAsync(saved.Id));

        await Service().DiscardAsync(note.Id);
        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);
    }

    [Fact]
    public async Task A_sale_leaves_the_global_when_its_customer_asks()
    {
        var other = (await TestStays.CheckedInAsync(database, BookingStatus.CheckedOut)).Id;
        await ChangeStayAsync(b => (b.SubtotalAmount, b.TaxAmount, b.TotalAmount, b.PaidAmount) = (1000m, 160m, 1160m, 1160m), other);
        await PayAsync(other, 1160m, PaymentProvider.Cash);
        var sales = (await Service().BoardAsync()).Accounts.Where(a => a.Id == _booking || a.Id == other).ToList();
        var draft = new GlobalDraft(Guid.CreateVersion7(), InvoicePeriod.Day, sales[0].ClosedOn, [.. sales.Select(a => a.Ref)], 5800m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareGlobalAsync(draft with { Total = 1m }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareGlobalAsync(draft with { From = sales[0].ClosedOn.AddDays(1) }));
        var global = await Service().PrepareGlobalAsync(draft);
        Assert.Equal(global.Id, (await Service().PrepareGlobalAsync(draft)).Id);
        Assert.Equal((InvoiceType.Global, "XAXX010101000", 2, 5000m, 800m), (global.Type, global.Document.Recipient.TaxId, global.Sales.Count, global.Document.Net, global.Document.Vat));
        Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == _booking || a.Id == other);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().PrepareAsync(new InvoiceDraft(Guid.CreateVersion7(), InvoiceSource.Stay, other, 1160m, Abroad)));

        var own = await Corrections().SplitAsync(Guid.CreateVersion7(), global.Id, new InvoiceRef(InvoiceSource.Stay, other), Abroad);

        var board = await Service().BoardAsync();
        Assert.Equal(("03", "01", "03"), (global.Document.Payment!.Form, own.Document.Payment!.Form, board.Prepared.Single(i => i.Type == InvoiceType.Global).Document.Payment!.Form));
        Assert.Equal((InvoiceType.Invoice, "X1234567", 1160m), (own.Type, own.Document.Recipient.ForeignTaxId, own.Document.Total));
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)CancelReason.SplitFromGlobal), Of(board, global.Id));
        var rest = Assert.Single(board.Prepared, i => i.Type == InvoiceType.Global);
        Assert.All(board.Prepared, i => Assert.Null(i.Related));
        Assert.Equal(_booking, Assert.Single(rest.Sales).Ref.Id);
        Assert.Equal([new InvoiceTax(TaxKind.Vat, 4000m, 16m, 640m)], rest.Document.Taxes);
    }

    /// <summary>
    /// Cada negocio decide cómo factura sus eventos, y el que empezó pago por pago termina así.
    /// </summary>
    [Fact]
    public async Task Events_follow_the_rule_of_the_business()
    {
        var (inquiry, first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await using var db = database.CreateContext();
        db.PrivateEventInquiries.Add(new E.PrivateEventInquiry
        {
            Id = inquiry, PropertyId = SeedIds.Property, EventType = PrivateEventType.Other, CustomTypeName = "Prueba", Title = "Evento de facturas", ClientName = "Laura Soto",
            ClientEmail = "laura@example.com", DesiredDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-2), EstimatedGuests = 10, Status = InquiryStatus.Confirmed,
            VenueFee = 10000m, TaxRatePercent = 16m, CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        db.Payments.AddRange(Pay(first, 5000m), Pay(second, 6600m));
        await db.SaveChangesAsync();

        try
        {
            async Task<IReadOnlyList<InvoiceAccount>> OfferedAsync() => [.. (await Service().BoardAsync()).Accounts.Where(a => a.Id == inquiry || a.InquiryId == inquiry)];
            async Task RuleAsync(EventInvoicing rule) => await Billing().SaveAsync(await Billing().GetAsync() with { Events = rule });

            var whole = Assert.Single(await OfferedAsync());
            Assert.Equal((InvoiceSource.Event, 11600m), (whole.Source, whole.Total));

            await RuleAsync(EventInvoicing.Never);
            Assert.Empty(await OfferedAsync());

            await RuleAsync(EventInvoicing.PerPayment);
            Assert.Equal([5000m, 6600m], (await OfferedAsync()).Select(a => a.Total).Order());
            var saved = await Service().PrepareAsync(new InvoiceDraft(Guid.CreateVersion7(), InvoiceSource.EventPayment, first, 5000m, Abroad));
            Assert.Equal(5000m, saved.Document.Total);

            await RuleAsync(EventInvoicing.AtEnd);
            var left = Assert.Single(await OfferedAsync());
            Assert.Equal((InvoiceSource.EventPayment, second), (left.Source, left.Id));
            await Service().DiscardAsync(saved.Id);

            whole = Assert.Single(await OfferedAsync());
            var full = await Service().PrepareAsync(new InvoiceDraft(Guid.CreateVersion7(), whole.Source, whole.Id, whole.Total, Abroad));
            Assert.Equal((10000m, 1600m), (full.Document.Net, full.Document.Vat));
            Assert.Empty(await OfferedAsync());
        }
        finally
        {
            await db.Invoices.IgnoreQueryFilters().Where(i => i.InquiryId == inquiry).ExecuteDeleteAsync();
            await db.Payments.IgnoreQueryFilters().Where(p => p.InquiryId == inquiry).ExecuteDeleteAsync();
            await db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == inquiry).ExecuteDeleteAsync();
        }

        E.Payment Pay(Guid id, decimal amount) => new()
        {
            Id = id, PropertyId = SeedIds.Property, InquiryId = inquiry, Provider = PaymentProvider.Transfer, PaymentType = PaymentType.Deposit, Amount = amount,
            Currency = "MXN", Status = PaymentStatus.Succeeded, PaidAtUtc = DateTime.UtcNow
        };
    }

    /// <summary>Se guarda de quién es y cuándo vence. Los archivos se borran de la memoria.</summary>
    [Fact]
    public async Task Checking_the_seal_keeps_no_secrets()
    {
        var (certificate, key, password) = TestSeal.Create("EKU9003173C9");
        await Billing().CheckSealAsync(certificate, key, password);

        Assert.All(key.Concat(certificate), b => Assert.Equal(0, b));
        var billing = await Billing().GetAsync();
        Assert.True(billing.IsSealed);
        Assert.Equal("EKU9003173C9", billing.Seal!.TaxId);

        var (stranger, strangerKey, strangerPassword) = TestSeal.Create("URE180429TM6");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().CheckSealAsync(stranger, strangerKey, strangerPassword));
        Assert.True((await Billing().GetAsync()).IsSealed);
    }

    /// <summary>El servidor no se fía de que la pantalla esconda los botones.</summary>
    [Fact]
    public async Task Without_a_session_nothing_is_saved()
    {
        var anonymous = Service(signedIn: false);
        var draft = await DraftAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => anonymous.PrepareAsync(draft));
        await Assert.ThrowsAsync<InvalidOperationException>(() => anonymous.DiscardAsync(draft.Command));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Addendas(signedIn: false).RemoveAsync(draft.Command));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Addendas(signedIn: false).SaveAsync(new Addenda(draft.Command, "URE180429TM6", "X", [new("Orden", null)])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing(signedIn: false).CheckSealAsync([1], [1], "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => anonymous.PrepareGlobalAsync(new GlobalDraft(Guid.CreateVersion7(), InvoicePeriod.Day, default, [], 0m)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections(signedIn: false).CancelAsync(draft.Command, CancelReason.Duplicate));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await Billing(signedIn: false).SaveAsync(await Billing().GetAsync()));
    }

    /// <summary>
    /// Quien ya tiene factura no vuelve a dictar sus datos, y nadie ve los de otra persona aunque compartan el correo.
    /// </summary>
    [Fact]
    public async Task A_returning_guest_brings_the_data_of_the_last_invoice()
    {
        var company = new InvoiceCustomer { Kind = PartyKind.Company, Residence = "MX", TaxId = "URE180429TM6", Name = "Universidad Ejemplo", Regime = "601", Use = "G03", PostalCode = "86991" };
        var (laura, other, mail) = (Guid.CreateVersion7(), Guid.CreateVersion7(), $"{Guid.NewGuid():N}@example.com");
        var second = (await TestStays.CheckedInAsync(database, BookingStatus.CheckedOut)).Id;
        await using var db = database.CreateContext();
        db.Guests.AddRange(Guest(laura, "Laura"), Guest(other, "Marco"));
        await db.SaveChangesAsync();
        await ChangeStayAsync(b => b.GuestId = laura);
        await ChangeStayAsync(b => (b.GuestId, b.PaidAmount) = (laura, b.TotalAmount), second);

        try
        {
            async Task<InvoiceAccount> SecondAsync() => (await Service().BoardAsync()).Accounts.Single(a => a.Id == second);
            Assert.Equal((mail, null), ((await SecondAsync()).Email, (await SecondAsync()).Past));

            var generic = await Service().PrepareAsync(await DraftAsync() with { Customer = new InvoiceCustomer { Residence = "MX", Name = "Laura Soto" } });
            Assert.Null((await SecondAsync()).Past);
            await Service().DiscardAsync(generic.Id);

            var saved = await Service().PrepareAsync(await DraftAsync() with { Customer = company });
            var past = (await SecondAsync()).Past!.Customer;
            Assert.Equal((PartyKind.Company, "MX", "URE180429TM6", "UNIVERSIDAD EJEMPLO", "601", "G03", "86991"),
                (past.Kind, past.Residence, past.TaxId, past.Name, past.Regime, past.Use, past.PostalCode));

            await ChangeStayAsync(b => b.GuestId = other, second);
            Assert.Null((await SecondAsync()).Past);

            await ChangeStayAsync(b => b.GuestId = laura, second);
            await Service().DiscardAsync(saved.Id);
            Assert.Null((await SecondAsync()).Past);

            await Service().PrepareAsync(await DraftAsync());
            Assert.Equal(("BR", "X1234567"), ((await SecondAsync()).Past!.Customer.Residence, (await SecondAsync()).Past!.Customer.TaxId));
        }
        finally
        {
            await db.Bookings.IgnoreQueryFilters().Where(b => b.GuestId == laura || b.GuestId == other).ExecuteUpdateAsync(s => s.SetProperty(b => b.GuestId, (Guid?)null));
            await db.Guests.IgnoreQueryFilters().Where(g => g.Id == laura || g.Id == other).ExecuteDeleteAsync();
        }

        E.Guest Guest(Guid id, string name) => new() { Id = id, PropertyId = SeedIds.Property, FirstName = name, LastName = "Soto", Email = mail, CreatedAtUtc = DateTime.UtcNow };
    }

    private async Task<InvoiceDraft> DraftAsync()
    {
        var account = (await Service().BoardAsync()).Accounts.Single(a => a.Id == _booking);
        return new InvoiceDraft(Guid.CreateVersion7(), account.Source, account.Id, account.Total, Abroad);
    }

    private static (InvoiceStatus, CancelReason?) Of(InvoiceBoard board, Guid id) => board.Invoices.Where(i => i.Id == id).Select(i => (i.Status, i.CancelReason)).Single();

    private async Task PayAsync(Guid booking, decimal amount, PaymentProvider provider)
    {
        _paid.Add(Guid.CreateVersion7());
        await using var db = database.CreateContext();
        db.Payments.Add(new E.Payment
        {
            Id = _paid[^1], PropertyId = SeedIds.Property, BookingId = booking, Provider = provider, PaymentType = PaymentType.Full, Amount = amount,
            Currency = "MXN", Status = PaymentStatus.Succeeded, PaidAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    /// <summary>Una devolución, sin tocar el saldo de la reserva. Sin decir de qué cobro, crea uno igual.</summary>
    private Task<Guid> RefundAsync(decimal amount, DateTime at) => RefundAsync(amount, amount, at, Guid.CreateVersion7());

    private async Task<Guid> RefundAsync(decimal? payment, decimal amount, DateTime at, Guid paid)
    {
        var refund = Guid.CreateVersion7();
        await using var db = database.CreateContext();
        if (payment is not null)
        {
            db.Payments.Add(Move(paid, PaymentType.Full, null));
            await db.SaveChangesAsync();
        }
        db.Payments.Add(Move(refund, PaymentType.Refund, paid));
        await db.SaveChangesAsync();
        return refund;

        E.Payment Move(Guid id, PaymentType type, Guid? refunds) => new()
        {
            Id = id, PropertyId = SeedIds.Property, BookingId = _booking, Provider = PaymentProvider.PosTerminal, PaymentType = type, Amount = amount,
            Currency = "MXN", Status = PaymentStatus.Succeeded, RefundsPaymentId = refunds, PaidAtUtc = at
        };
    }

    private async Task ChangeStayAsync(Action<E.Booking> change, Guid? id = null)
    {
        await using var db = database.CreateContext();
        change(await db.Bookings.IgnoreQueryFilters().SingleAsync(b => b.Id == (id ?? _booking)));
        await db.SaveChangesAsync();
    }

    private InvoiceService Service(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries);

    private BillingService Billing(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries);

    private InvoiceAddendas Addendas(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries);

    private InvoiceCorrections Corrections(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries, _clock);

    private InvoicingAccess Access(bool signedIn)
    {
        var user = new ClaimsPrincipal(signedIn
            ? new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()), new Claim(ClaimTypes.Role, nameof(UserRole.Admin))], "test")
            : new ClaimsIdentity());
        var principal = new PrincipalAccessor(new FixedHttp { HttpContext = new DefaultHttpContext { User = user } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new InvoicingAccess(new Tenant(), new SessionUser(principal), principal,
            new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance));
    }

    /// <summary>Un país inventado con las piezas que se le den.</summary>
    private sealed class Neighbor(IInvoiceRules? invoices) : ICountryInvoicing
    {
        private static readonly MexicoInvoicing Mexico = new();

        public string Country => "UY";
        public string Currency => "MXN";
        public ITaxIdRules TaxIds => Mexico.TaxIds;
        public ITaxCatalog Catalog => Mexico.Catalog;
        public ITaxRateRules? Rates => null;
        public IInvoiceRules? Invoices => invoices;
        public ISealRules? Seal => null;
        public IGlobalInvoiceRules? Global => null;
        public IInvoiceFileRules? File => null;
        public IInvoicePrintRules? Print => null;
    }

    /// <summary>Parte cada cuenta en dos documentos iguales, sin impuestos.</summary>
    private sealed class TwoDocuments : IInvoiceRules
    {
        public bool HasAddenda => false;

        public IReadOnlyList<InvoiceProblem> CheckIssuer(InvoiceIssuer issuer) => [];

        public InvoicePlan Plan(InvoiceRequest request)
        {
            var half = request.Charges.Sum(c => c.Paid) / 2m;
            var document = new InvoiceDocument("Prueba", new InvoiceRecipient("1", "CLIENTE", "", "", ""), [new InvoiceLine(ChargeKind.Other, "Mitad", half, [])]);
            return new InvoicePlan([document, document], []);
        }

        public InvoiceDocument CreditNote(InvoiceDocument original, decimal amount, string description) => throw new NotSupportedException();

        public string CancelCode(CancelReason reason) => "";
    }

    /// <summary>
    /// El de serie comparte el contexto entre instancias, y aquí hay varias sesiones en la misma prueba.
    /// </summary>
    private sealed class FixedHttp : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
