using System.Xml.Linq;
using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>Cancelar lo ya timbrado, con un SAT inventado. Ninguna prueba sale a internet.</summary>
public sealed partial class InvoiceServiceSqlTests
{
    private static readonly InvoiceCustomer School = new() { Kind = PartyKind.Company, Residence = "MX", TaxId = "URE180429TM6", Name = "Universidad Ejemplo", Regime = "601", Use = "G03", PostalCode = "86991" };
    private static readonly FiscalStatus Live = new(true, false, CancelPath.NeedsCustomer, CancelProgress.None);
    private static readonly FiscalStatus Gone = new(true, true, CancelPath.Unknown, CancelProgress.None);

    /// <summary>Pedirla no basta: la cuenta se libera cuando el SAT confirma, y con «no se hizo» no vuelve.</summary>
    [Theory]
    [InlineData(CancelReason.Duplicate, true)]
    [InlineData(CancelReason.NotDone, false)]
    public async Task The_account_is_freed_only_when_the_cancellation_is_confirmed(CancelReason reason, bool comesBack)
    {
        var saved = await StampedAsync();
        await Corrections().CancelAsync(saved.Id, reason);
        await Corrections().CancelAsync(saved.Id, reason);
        Assert.Single((await ViewAsync(saved.Id)).Cancellations);

        _provider.Status = Live with { Progress = CancelProgress.InProcess };
        await Cancels().SendAsync(saved.Id);
        var asked = await ViewAsync(saved.Id);
        Assert.Equal((InvoiceStatus.Prepared, CancelState.Asking, (DateOnly?)new DateOnly(2027, 1, 6), true), (asked.Status, asked.Cancelling!.State, asked.Cancelling.AnswerBy, asked.Cancelling.HasReceipt));
        Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == _booking);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad));

        _provider.Status = Gone;
        await Canceller().RunAsync();
        Assert.Equal(CancelState.Asking, (await ViewAsync(saved.Id)).Cancelling!.State);
        _clock.Now += CancelSender.Asking;
        await Canceller().RunAsync();

        var done = await ViewAsync(saved.Id);
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)reason, CancelState.Cancelled), (done.Status, done.CancelReason, done.Cancellations.Single().State));
        Assert.Equal(comesBack, (await Service().BoardAsync()).Accounts.Any(a => a.Id == _booking));
        Assert.Single(_provider.Cancelled);
        Assert.Equal(FakeProvider.Receipt, await Cancels().ReceiptAsync(saved.Id));
    }

    /// <summary>Un dato mal: la nueva se timbra primero y nombra a la anterior; hasta entonces no se pide nada.</summary>
    [Fact]
    public async Task A_wrong_detail_stamps_the_new_one_before_cancelling_the_old()
    {
        var saved = await StampedAsync(School);
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, School with { Name = "Universidad Corregida" });
        Assert.Equal(CancelState.Held, (await ViewAsync(saved.Id)).Cancelling!.State);
        await Cancels().SendAsync(saved.Id);
        await Canceller().RunAsync();
        Assert.Empty(_provider.Cancelled);

        _provider.Status = Gone;
        await StampAsync(again.Id);
        Assert.Contains($"UUID=\"{FakeProvider.Folio}\"", _provider.Sent[^1].File);
        await Canceller().RunAsync();

        var folio = (await StampOfAsync(again.Id))!.FiscalId;
        var order = XElement.Parse(Assert.Single(_provider.Cancelled)).Descendants().Single(e => e.Name.LocalName == "Folio");
        Assert.Equal(("01", folio, FakeProvider.Folio), ((string?)order.Attribute("Motivo"), (string?)order.Attribute("FolioSustitucion"), (string?)order.Attribute("UUID")));
        Assert.Equal((InvoiceStatus.Cancelled, (CancelReason?)CancelReason.Replaced), Of(await Service().BoardAsync(), saved.Id));
        Assert.Equal(InvoiceStatus.Prepared, (await ViewAsync(again.Id)).Status);
    }

    /// <summary>Con el RFC de otro cliente es al revés: el SAT pide cancelar antes de emitir la correcta, sin ligarlas.</summary>
    [Fact]
    public async Task Another_customer_waits_until_the_old_one_is_cancelled()
    {
        var saved = await StampedAsync(School);
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad);
        Assert.True((await ViewAsync(again.Id)).WaitsForCancel);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping().BeginAsync(again.Id));

        _provider.Status = Gone;
        await Cancels().SendAsync(saved.Id);
        Assert.Contains("Motivo=\"02\"", Assert.Single(_provider.Cancelled));
        Assert.Contains("FolioSustitucion=\"\"", _provider.Cancelled[0]);
        Assert.False((await ViewAsync(again.Id)).WaitsForCancel);

        await StampAsync(again.Id);
        Assert.Equal(StampState.Stamped, (await StampOfAsync(again.Id))!.State);
        Assert.DoesNotContain("CfdiRelacionados", _provider.Sent[^1].File);
    }

    /// <summary>La que iba a sustituir puede rechazarse y corregirse otra vez, o descartarse. La original nunca queda en el aire.</summary>
    [Fact]
    public async Task The_replacement_can_be_fixed_again_or_discarded()
    {
        var saved = await StampedAsync(School);
        var first = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, School with { Name = "Otra Vez Mal" });
        _provider.Reply = new StampReply(StampOutcome.Rejected, null, null, "El campo Nombre del receptor");
        await StampAsync(first.Id);
        _provider.Reply = null;

        var second = await Corrections().ReplaceAsync(Guid.CreateVersion7(), first.Id, School with { Name = "Ahora Bien" });
        Assert.Equal(second.Id, (await ViewAsync(saved.Id)).Cancelling!.ReplacementId);
        await Service().DiscardAsync(second.Id);

        var back = await ViewAsync(saved.Id);
        Assert.Equal((InvoiceStatus.Prepared, false, 0), (back.Status, back.IsSuperseded, back.Cancellations.Count));
        var third = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, School with { Name = "Ahora Bien" });
        await StampAsync(third.Id);
        Assert.Contains($"UUID=\"{FakeProvider.Folio}\"", _provider.Sent[^1].File);
    }

    /// <summary>El rechazo anterior sigue a la vista en el SAT: no cuenta como respuesta de la segunda solicitud.</summary>
    [Fact]
    public async Task A_refused_cancellation_is_asked_again_or_kept()
    {
        var saved = await StampedAsync();
        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);
        _provider.Status = Live with { Progress = CancelProgress.Refused };
        await Cancels().SendAsync(saved.Id);
        Assert.Equal(CancelState.Refused, (await ViewAsync(saved.Id)).Cancelling!.State);

        _clock.Now += TimeSpan.FromMinutes(1);
        await Cancels().AgainAsync(saved.Id);
        await Cancels().AgainAsync(saved.Id);
        await Cancels().SendAsync(saved.Id);
        var second = await ViewAsync(saved.Id);
        Assert.Equal((2, CancelState.Sending, true), (second.Cancellations.Count, second.Cancelling!.State, second.WasRefused));

        _provider.Status = Live with { Progress = CancelProgress.InProcess };
        await Cancels().SendAsync(saved.Id);
        _provider.Status = Live with { Progress = CancelProgress.Expired };
        await Cancels().SendAsync(saved.Id);
        Assert.Equal((CancelState.Refused, true), ((await ViewAsync(saved.Id)).Cancelling!.State, (await ViewAsync(saved.Id)).Cancelling!.IsExpired));

        await Cancels().KeepAsync(saved.Id);
        var kept = await ViewAsync(saved.Id);
        Assert.Equal((InvoiceStatus.Prepared, null, CancelState.Kept), (kept.Status, kept.Cancelling, kept.Cancellations[^1].State));
        _clock.Now += TimeSpan.FromMinutes(1);
        await Corrections().CancelAsync(saved.Id, CancelReason.NotDone);
        Assert.Equal(3, (await ViewAsync(saved.Id)).Cancellations.Count);
    }

    /// <summary>Dejarla vigente descarta la que esperaba su lugar, pero no una que ya está timbrada.</summary>
    [Fact]
    public async Task Keeping_it_discards_the_one_that_was_waiting()
    {
        var saved = await StampedAsync(School);
        var other = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad);
        _provider.Status = Live with { Progress = CancelProgress.Refused };
        await Cancels().SendAsync(saved.Id);
        await Cancels().KeepAsync(saved.Id);
        Assert.Equal((InvoiceStatus.Discarded, false), ((await ViewAsync(other.Id)).Status, (await ViewAsync(saved.Id)).IsSuperseded));

        _clock.Now += TimeSpan.FromMinutes(1);
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, School with { Name = "Universidad Corregida" });
        await StampAsync(again.Id);
        _provider.Status = Live with { Progress = CancelProgress.InProcess };
        await Cancels().SendAsync(again.Id);
        _provider.Status = Live with { Progress = CancelProgress.Refused };
        await Cancels().SendAsync(saved.Id);
        Assert.Equal(CancelState.Refused, (await ViewAsync(saved.Id)).Cancelling!.State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Cancels().KeepAsync(saved.Id));
    }

    /// <summary>Sin respuesta se repite la misma solicitud firmada; un motivo claro la detiene.</summary>
    [Fact]
    public async Task Without_an_answer_the_same_request_is_repeated_and_a_reason_stops_it()
    {
        var saved = await StampedAsync();
        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);
        _provider.CancelReply = new CancelReply(CancelOutcome.Unavailable);
        await Cancels().SendAsync(saved.Id);
        Assert.Equal(CancelState.Sending, (await ViewAsync(saved.Id)).Cancelling!.State);
        await Canceller().RunAsync();
        Assert.Single(_provider.Cancelled);

        _provider.CancelReply = new CancelReply(CancelOutcome.Rejected, null, "203 - No corresponde");
        _clock.Now += TimeSpan.FromMinutes(1);
        await Canceller().RunAsync();
        Assert.Single(_provider.Cancelled.Distinct());
        Assert.Equal((CancelState.Failed, "203 - No corresponde"), ((await ViewAsync(saved.Id)).Cancelling!.State, (await ViewAsync(saved.Id)).Cancelling!.Problem));
        _clock.Now += TimeSpan.FromDays(2);
        await Canceller().RunAsync();
        Assert.Equal(2, _provider.Cancelled.Count);
    }

    /// <summary>Con una nota de crédito vigente no se cancela; la nota timbrada sí, y su reembolso queda otra vez pendiente.</summary>
    [Fact]
    public async Task A_credit_note_is_cancelled_before_its_invoice()
    {
        var saved = await StampedAsync();
        var refund = await RefundAsync(1160m, DateTime.UtcNow.AddSeconds(1));
        var note = await Corrections().CreditAsync(Guid.CreateVersion7(), saved.Id, refund);
        await StampAsync(note.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CancelAsync(saved.Id, CancelReason.Duplicate));

        _provider.Status = Gone;
        await Corrections().CancelAsync(note.Id, CancelReason.Duplicate);
        await Cancels().SendAsync(note.Id);
        Assert.Equal(InvoiceStatus.Cancelled, (await ViewAsync(note.Id)).Status);
        Assert.Equal(refund, Assert.Single(await Corrections().RefundsAsync(saved.Id)).Id);

        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CreditAsync(Guid.CreateVersion7(), saved.Id, refund));
    }

    /// <summary>La venta que sale de una global timbrada, y la global sin ella, esperan a que se cancele la primera.</summary>
    [Fact]
    public async Task A_sale_leaves_a_stamped_global_after_it_is_cancelled()
    {
        var sale = (await Service().BoardAsync()).Accounts.Single(a => a.Id == _booking);
        var global = await Service().PrepareGlobalAsync(new GlobalDraft(Guid.CreateVersion7(), InvoicePeriod.Day, sale.ClosedOn, [sale.Ref], sale.Total));
        await StampAsync(global.Id);
        var own = await Corrections().SplitAsync(Guid.CreateVersion7(), global.Id, sale.Ref, Abroad);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping().BeginAsync(own.Id));

        _provider.Status = Gone;
        await Cancels().SendAsync(global.Id);
        Assert.Contains("Motivo=\"04\"", Assert.Single(_provider.Cancelled));
        await StampAsync(own.Id);
        Assert.Equal(StampState.Stamped, (await StampOfAsync(own.Id))!.State);
    }

    /// <summary>La pantalla y el trabajo en segundo plano pueden preguntar a la vez.</summary>
    [Fact]
    public async Task Two_checks_at_once_end_in_one_cancellation()
    {
        var saved = await StampedAsync();
        await Corrections().CancelAsync(saved.Id, CancelReason.Duplicate);
        _provider.Status = Gone;
        await Task.WhenAll(Cancels().SendAsync(saved.Id), Canceller().RunAsync(), Cancels().SendAsync(saved.Id));
        await Cancels().SendAsync(saved.Id);

        Assert.Equal(InvoiceStatus.Cancelled, (await ViewAsync(saved.Id)).Status);
        Assert.Single(_provider.Cancelled.Distinct());
    }

    [Fact]
    public async Task Only_who_can_edit_cancels_and_everyone_sees_who_did_it()
    {
        var saved = await StampedAsync();
        Assert.Equal(CancelPath.NeedsCustomer, await Cancels().PathAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections(signedIn: false).CancelAsync(saved.Id, CancelReason.Duplicate));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Cancels(signedIn: false).SendAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Cancels(signedIn: false).AgainAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Cancels(signedIn: false).KeepAsync(saved.Id));

        var board = await Service().BoardAsync();
        Assert.NotEmpty(board.People[board.Invoices.Single(i => i.Id == saved.Id).CreatedById!.Value]);
    }

    private async Task<InvoiceView> StampedAsync(InvoiceCustomer? customer = null)
    {
        var draft = await DraftAsync();
        var saved = await Service().PrepareAsync(customer is null ? draft : draft with { Customer = customer });
        await StampAsync(saved.Id);
        return saved;
    }

    private async Task StampAsync(Guid id)
    {
        await Stamping().BeginAsync(id);
        await Stamping().SendAsync(id);
    }

    private async Task<InvoiceView> ViewAsync(Guid id) => (await Service().BoardAsync()).Invoices.Single(i => i.Id == id);

    private CancelSender Canceller() => new(new SqlContextFactory(database), _provider, _countries, new OneSeal(), _clock, NullLogger<CancelSender>.Instance);

    private InvoiceCancelService Cancels(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries, _provider, Canceller(), _clock);
}
