using System.Xml.Linq;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>De la factura preparada a la timbrada, con un proveedor inventado. Ninguna prueba gasta timbres.</summary>
public sealed partial class InvoiceServiceSqlTests
{
    private readonly FakeProvider _provider = new();
    private readonly MovingClock _clock = new();

    [Fact]
    public async Task A_stamped_invoice_keeps_its_file_and_can_no_longer_be_discarded()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        Assert.True(await Stamping().CanStampAsync("MX", "EKU9003173C9"));
        await Stamping().BeginAsync(saved.Id);
        Assert.Equal(StampState.Sending, (await StampOfAsync(saved.Id))!.State);

        await Stamping().SendAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        await Stamping().BeginAsync(saved.Id);

        var stamp = (await StampOfAsync(saved.Id))!;
        Assert.Equal((StampState.Stamped, FakeProvider.Folio, true, (DateTime?)null), (stamp.State, stamp.FiscalId, stamp.IsTest, stamp.NextAttemptAt));
        Assert.Single(_provider.Sent);
        Assert.Empty(SatSchema.ProblemsOf((await Stamping().FileAsync(saved.Id))!));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().DiscardAsync(saved.Id));
        Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == _booking);
    }

    /// <summary>La pudo haber timbrado: se repite el mismo archivo con la misma clave, cada vez más espaciado.</summary>
    [Fact]
    public async Task Without_an_answer_the_same_file_is_sent_again_on_its_own()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        _provider.Reply = new StampReply(StampOutcome.Unavailable);
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        Assert.Equal(StampState.Waiting, (await StampOfAsync(saved.Id))!.State);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().DiscardAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().CancelAsync(saved.Id, CancelReason.Duplicate));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, Abroad));

        await Sender().RunAsync();
        Assert.Single(_provider.Sent);

        _provider.Reply = null;
        _clock.Now += TimeSpan.FromMinutes(1);
        await Sender().RunAsync();
        Assert.Equal(StampState.Stamped, (await StampOfAsync(saved.Id))!.State);
        Assert.Equal(2, _provider.Sent.Count);
        Assert.Single(_provider.Sent.Distinct());
    }

    /// <summary>Un fallo inesperado, o un timbre que no se puede leer, queda en espera: no se pierde ni se duplica.</summary>
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "<esto no es un timbre")]
    public async Task Anything_odd_leaves_the_invoice_waiting(bool breaks, string? stamp)
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        await Stamping().BeginAsync(saved.Id);
        _provider.Breaks = breaks;
        _provider.Reply = stamp is null ? null : new StampReply(StampOutcome.Stamped, stamp);
        await Stamping().SendAsync(saved.Id);

        var waiting = (await StampOfAsync(saved.Id))!;
        Assert.Equal(StampState.Waiting, waiting.State);
        Assert.NotNull(waiting.NextAttemptAt);

        (_provider.Breaks, _provider.Reply) = (false, null);
        await Stamping().SendAsync(saved.Id);
        Assert.Equal(StampState.Stamped, (await StampOfAsync(saved.Id))!.State);
        Assert.Single(_provider.Sent.Select(s => s.Key).Distinct());
    }

    /// <summary>Si la aplicación se detuvo a medio envío, el trabajo en segundo plano la retoma al vencer su turno.</summary>
    [Fact]
    public async Task An_interrupted_send_is_resumed_and_never_doubled()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        await Stamping().BeginAsync(saved.Id);
        using var stop = new CancellationTokenSource();
        _provider.Stop = stop;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Stamping().SendAsync(saved.Id, stop.Token));
        _provider.Stop = null;

        await Sender().SendAsync(saved.Id, now: true);
        Assert.Single(_provider.Sent);

        _clock.Now += StampSender.Turn;
        await Task.WhenAll(Sender().RunAsync(), Sender().RunAsync());
        Assert.Equal(StampState.Stamped, (await StampOfAsync(saved.Id))!.State);
        Assert.Equal(2, _provider.Sent.Count);
    }

    /// <summary>La factura guardó una copia de los datos del negocio: repetirla sin actualizarla daría el mismo rechazo.</summary>
    [Fact]
    public async Task A_rejection_about_the_business_is_sent_again_with_todays_data()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        _provider.Reply = new StampReply(StampOutcome.Rejected, null, "CFDI40126", "CFDI40126 - El campo LugarExpedicion, no contiene un valor del catálogo c_CodigoPostal.");
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        Assert.Equal(StampPlace.Business, (await StampOfAsync(saved.Id))!.Issue!.Place);

        var billing = await Billing().GetAsync();
        await Billing().SaveAsync(billing with { PostalCode = "06600" });
        _provider.Reply = null;
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);

        Assert.Equal(StampState.Stamped, (await StampOfAsync(saved.Id))!.State);
        var file = XElement.Parse(_provider.Sent[^1].File);
        Assert.Equal(("06600", billing.PostalCode), (file.Attribute("LugarExpedicion")!.Value, XElement.Parse(_provider.Sent[0].File).Attribute("LugarExpedicion")!.Value));
        Assert.Empty(SatSchema.ProblemsOf((await Stamping().FileAsync(saved.Id))!));
    }

    /// <summary>Un rechazo por otra causa no cambia en silencio los datos con que se preparó.</summary>
    [Fact]
    public async Task Any_other_rejection_keeps_the_business_data_it_was_prepared_with()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        var billing = await Billing().GetAsync();
        _provider.Reply = new StampReply(StampOutcome.Rejected, null, "401", "401 - El rango de la fecha de generación no debe de ser mayor a 72 horas para la emisión del timbre.");
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        await Billing().SaveAsync(billing with { PostalCode = "06600" });
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);

        Assert.Equal(billing.PostalCode, XElement.Parse(_provider.Sent[^1].File).Attribute("LugarExpedicion")!.Value);
    }

    /// <summary>Sin timbres la factura no tiene la culpa: espera y sale sola cuando haya.</summary>
    [Fact]
    public async Task Without_stamps_left_it_waits_and_says_why()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        _provider.Reply = new StampReply(StampOutcome.NotAuthorized, null, "S2000", "S2000 - El saldo del cliente se ha agotado");
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);

        var stamp = (await StampOfAsync(saved.Id))!;
        Assert.Equal((StampState.Waiting, "NoStamps"), (stamp.State, stamp.Issue!.Key));
    }

    /// <summary>El rechazo dice qué dato es. Al corregirlo sale otra factura, sin mencionar a la que nunca se timbró.</summary>
    [Fact]
    public async Task A_rejected_invoice_can_be_fixed_and_sent_again()
    {
        var company = new InvoiceCustomer { Kind = PartyKind.Company, Residence = "MX", TaxId = "URE180429TM6", Name = "Universidad Ejemplo", Regime = "601", Use = "G03", PostalCode = "86991" };
        var saved = await Service().PrepareAsync(await DraftAsync() with { Customer = company });
        _provider.Reply = new StampReply(StampOutcome.Rejected, null, "CFDI40145", "CFDI40145 - El campo Nombre del receptor no pertenece al Rfc.", new string('x', 3000));
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);

        var stamp = (await StampOfAsync(saved.Id))!;
        Assert.Equal((StampState.Rejected, (InvoiceField?)InvoiceField.Name, 2000), (stamp.State, stamp.Issue?.Field, stamp.Detail!.Length));

        _provider.Reply = null;
        var again = await Corrections().ReplaceAsync(Guid.CreateVersion7(), saved.Id, company with { Name = "Universidad Robotica Española" });
        await Stamping().BeginAsync(again.Id);
        await Stamping().SendAsync(again.Id);
        Assert.Equal(StampState.Stamped, (await StampOfAsync(again.Id))!.State);
        Assert.DoesNotContain("CfdiRelacionados", _provider.Sent[^1].File);
        Assert.NotEqual(_provider.Sent[0].Key, _provider.Sent[^1].Key);
    }

    /// <summary>Una rechazada sin nada que corregir se firma de nuevo, con otra clave.</summary>
    [Fact]
    public async Task A_rejected_invoice_is_signed_again_or_discarded()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        _provider.Reply = new StampReply(StampOutcome.Rejected, null, null, "Sin timbres disponibles");
        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        Assert.Null((await StampOfAsync(saved.Id))!.Issue?.Field);

        await Stamping().BeginAsync(saved.Id);
        await Stamping().SendAsync(saved.Id);
        Assert.Equal(2, _provider.Sent.Select(s => s.Key).Distinct().Count());
        await Service().DiscardAsync(saved.Id);
        Assert.Contains((await Service().BoardAsync()).Accounts, a => a.Id == _booking);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping().BeginAsync(saved.Id));
    }

    [Fact]
    public async Task Nothing_is_signed_without_permission_a_seal_or_a_provider()
    {
        var saved = await Service().PrepareAsync(await DraftAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping(signedIn: false).BeginAsync(saved.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping(signedIn: false).SendAsync(saved.Id));

        _provider.IsEnabled = false;
        Assert.False(await Stamping().CanStampAsync("MX", "EKU9003173C9"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Stamping().BeginAsync(saved.Id));
        _provider.IsEnabled = true;
        Assert.False(await Stamping().CanStampAsync("MX", "URE180429TM6"));
        Assert.False(await Stamping().CanStampAsync("UY", "EKU9003173C9"));
        Assert.Null(await StampOfAsync(saved.Id));
        Assert.Empty(_provider.Sent);
    }

    private async Task<StampView?> StampOfAsync(Guid id) => (await Service().BoardAsync()).Invoices.Single(i => i.Id == id).Stamp;

    private StampSender Sender() => new(new SqlContextFactory(database), _provider, _countries, _clock, NullLogger<StampSender>.Instance);

    private InvoiceStampingService Stamping(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries, new OneSeal(), _provider, Sender(), _clock);

    private sealed class OneSeal : ISealSource
    {
        private static readonly BusinessSeal Seal = TestSeal.Create("EKU9003173C9") is var (certificate, key, password) ? new(certificate, key, password) : null!;

        public Task<BusinessSeal?> FindAsync(Guid propertyId, string taxId, CancellationToken ct = default) => Task.FromResult(taxId == "EKU9003173C9" ? Seal : null);
    }

    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 18, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Timbra lo que le llegue, salvo que se le diga qué contestar.</summary>
    private sealed class FakeProvider : IStampingProvider
    {
        public const string Folio = "5FB2822E-396D-4725-8521-CDC4BDD20CCF";

        public bool IsEnabled { get; set; } = true;
        public bool IsTest => true;
        public bool Breaks { get; set; }

        /// <summary>Apaga la aplicación a medio envío.</summary>
        public CancellationTokenSource? Stop { get; set; }

        public StampReply? Reply { get; set; }
        public List<(string File, Guid Key)> Sent { get; } = [];
        public const string Receipt = "<Acuse/>";
        public CancelReply? CancelReply { get; set; }
        public FiscalStatus? Status { get; set; } = new(true, false, CancelPath.NeedsCustomer, CancelProgress.None);
        public List<string> Cancelled { get; } = [];

        public Task<CancelReply> CancelAsync(string signedRequest, CancellationToken ct = default)
        {
            lock (Cancelled) Cancelled.Add(signedRequest);
            return Task.FromResult(CancelReply ?? new CancelReply(CancelOutcome.Received, Receipt));
        }

        public Task<FiscalStatus?> StatusAsync(string query, CancellationToken ct = default) => Task.FromResult(Status);

        /// <summary>La primera lleva siempre el mismo folio; las demás, uno propio.</summary>
        private string FolioOf(Guid key) => key == Sent[0].Key ? Folio.ToLowerInvariant() : key.ToString("D");

        public Task<StampReply> StampAsync(string signedFile, Guid key, CancellationToken ct = default)
        {
            lock (Sent) Sent.Add((signedFile, key));
            Stop?.Cancel();
            ct.ThrowIfCancellationRequested();
            if (Breaks) throw new IOException("se cortó");
            return Task.FromResult(Reply ?? new StampReply(StampOutcome.Stamped, $"""
                <tfd:TimbreFiscalDigital xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="1.1" UUID="{FolioOf(key)}" FechaTimbrado="2027-01-01T12:30:00" RfcProvCertif="SPR190613I52" SelloCFD="{XElement.Parse(signedFile).Attribute("Sello")!.Value}" NoCertificadoSAT="30001000000500003456" SelloSAT="sat" />
                """));
        }

        public Task<StampBalance?> BalanceAsync(CancellationToken ct = default) => Task.FromResult<StampBalance?>(new(9, 1, false));
    }
}
