using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Notifications.Email.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>
/// La bandeja de salida contra SQL Server: encolar, entregar, reintentar,
/// los avisos de Resend y el dominio propio de la propiedad. Cada prueba usa
/// direcciones propias y lo borra todo al terminar.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class EmailDeliverySqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string Platform = "correo.aurastay.com";

    private readonly string _run = Guid.NewGuid().ToString("N")[..8];
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.EmailMessages.Where(m => m.ToAddress.Contains(_run)).ExecuteDeleteAsync();
        await db.EmailSuppressions.Where(s => s.Address.Contains(_run)).ExecuteDeleteAsync();
        await db.PropertyEmailSettings.Where(s => s.PropertyId == SeedIds.Property).ExecuteDeleteAsync();
    }

    /// <summary>Encolar deja el correo listo, con el remitente de la plataforma y la dirección en minúsculas.</summary>
    [Fact]
    public async Task Enqueuing_stores_a_ready_message()
    {
        await using var db = database.CreateContext();

        var message = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", $" Ana.{_run}@Example.com ", "Ana", Content(), null);

        Assert.Equal(EmailStatus.Queued, message.Status);
        Assert.Equal($"ana.{_run}@example.com", message.ToAddress);
        Assert.EndsWith($"@{Platform}>", message.FromAddress);
    }

    /// <summary>Una pasada del worker lo entrega y guarda el id del proveedor.</summary>
    [Fact]
    public async Task The_dispatcher_sends_what_is_due()
    {
        await using var db = database.CreateContext();
        var message = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("ok"), null, Content(), null);
        var transport = new Transport(EmailSendResult.Sent("re_ok"));

        await Dispatcher(db, transport).DispatchDueAsync();

        await using var check = database.CreateContext();
        var row = await check.EmailMessages.SingleAsync(m => m.Id == message.Id);
        Assert.Equal((EmailStatus.Sent, "re_ok", 1), (row.Status, row.ProviderMessageId, row.Attempts));
        Assert.Contains(transport.Sent, m => m.Id == message.Id);
    }

    /// <summary>
    /// Un fallo pasajero se reintenta más tarde, cada vez más espaciado, y al
    /// quinto intento se da por fallido.
    /// </summary>
    [Fact]
    public async Task Transient_failures_back_off_and_finally_fail()
    {
        await using var db = database.CreateContext();
        var message = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("retry"), null, Content(), null);
        var dispatcher = Dispatcher(db, new Transport(EmailSendResult.Transient("HTTP 503")));

        await dispatcher.DispatchDueAsync();
        var row = await db.EmailMessages.SingleAsync(m => m.Id == message.Id);
        Assert.Equal((EmailStatus.Queued, 1), (row.Status, row.Attempts));
        Assert.Equal(_time.GetUtcNow().UtcDateTime + EmailDispatcher.Backoff(1), row.NextAttemptAtUtc);

        await dispatcher.DispatchDueAsync();
        Assert.Equal(1, row.Attempts);

        for (var i = 1; i < EmailDispatcher.MaxAttempts; i++)
        {
            _time.Advance(EmailDispatcher.Backoff(i));
            await dispatcher.DispatchDueAsync();
        }

        Assert.Equal((EmailStatus.Failed, EmailDispatcher.MaxAttempts, "HTTP 503"), (row.Status, row.Attempts, row.LastError));
    }

    /// <summary>Un rechazo definitivo no se reintenta.</summary>
    [Fact]
    public async Task Permanent_failures_stop_at_once()
    {
        await using var db = database.CreateContext();
        var message = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("bad"), null, Content(), null);

        await Dispatcher(db, new Transport(EmailSendResult.Permanent("Invalid `to` field"))).DispatchDueAsync();

        var row = await db.EmailMessages.SingleAsync(m => m.Id == message.Id);
        Assert.Equal((EmailStatus.Failed, 1), (row.Status, row.Attempts));
    }

    /// <summary>
    /// El aviso de entregado lo marca; un rebote definitivo suprime la
    /// dirección, y el siguiente correo a ella ya no sale.
    /// </summary>
    [Fact]
    public async Task Provider_notices_update_status_and_suppress_bounces()
    {
        await using var db = database.CreateContext();
        var delivered = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("good"), null, Content(), null);
        _time.Advance(TimeSpan.FromSeconds(1));
        var bounced = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("gone"), null, Content(), null);
        await Dispatcher(db, new Sequence($"re_d_{_run}", $"re_b_{_run}")).DispatchDueAsync();

        var handler = new EmailEventHandler(db, _time, NullLogger<EmailEventHandler>.Instance);
        Assert.True(await handler.ApplyAsync(Notice("email.delivered", $"re_d_{_run}")));
        Assert.True(await handler.ApplyAsync(Notice("email.bounced", $"re_b_{_run}", "Permanent")));
        Assert.False(await handler.ApplyAsync("no es json"));

        await using var check = database.CreateContext();
        Assert.Equal(EmailStatus.Delivered, (await check.EmailMessages.SingleAsync(m => m.Id == delivered.Id)).Status);
        Assert.Equal(EmailStatus.Bounced, (await check.EmailMessages.SingleAsync(m => m.Id == bounced.Id)).Status);
        Assert.True(await check.EmailSuppressions.AnyAsync(s => s.Address == Address("gone")));

        var again = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("gone"), null, Content(), null);
        Assert.Equal(EmailStatus.Suppressed, again.Status);
    }

    /// <summary>Un rebote pasajero (buzón lleno) no suprime la dirección.</summary>
    [Fact]
    public async Task Transient_bounces_do_not_suppress()
    {
        await using var db = database.CreateContext();
        await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("full"), null, Content(), null);
        await Dispatcher(db, new Sequence($"re_f_{_run}")).DispatchDueAsync();

        await new EmailEventHandler(db, _time, NullLogger<EmailEventHandler>.Instance).ApplyAsync(Notice("email.bounced", $"re_f_{_run}", "Transient"));

        Assert.False(await db.EmailSuppressions.AnyAsync(s => s.Address == Address("full")));
    }

    /// <summary>
    /// El dominio propio se conecta pendiente, con sus registros; cuando el
    /// proveedor lo verifica, los correos nuevos salen con él; al quitarlo,
    /// vuelven a salir con el de AuraStay.
    /// </summary>
    [Fact]
    public async Task An_own_domain_signs_once_verified_and_can_be_removed()
    {
        var registry = new Registry();
        await using var db = database.CreateContext();
        var service = Settings(db, registry);

        var connected = await service.ConnectDomainAsync($"https://Hotel-{_run}.MX/");
        Assert.Equal((EmailDomainStatus.Pending, $"hotel-{_run}.mx", false), (connected.DomainStatus, connected.CustomDomain, connected.UsesCustomDomain));
        Assert.Equal(2, connected.DnsRecords.Count);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ConnectDomainAsync("otro.mx"));

        registry.Status = "verified";
        await service.SaveSenderAsync("Aura Tulum", "Recepcion@Hotel.mx", "hola");
        var verified = await service.CheckDomainAsync();
        Assert.True(verified.UsesCustomDomain);
        Assert.Equal($"\"Aura Tulum\" <hola@hotel-{_run}.mx>", verified.From);
        Assert.Equal(1, registry.Verifications);

        var message = await Outbox().EnqueueAsync(SeedIds.Property, "staff.invitation", Address("own"), null, Content(), null);
        Assert.Equal(verified.From, message.FromAddress);
        Assert.Equal("recepcion@hotel.mx", message.ReplyTo);

        await service.RemoveDomainAsync();
        var back = await service.GetAsync();
        Assert.False(back.UsesCustomDomain);
        Assert.Null(back.CustomDomain);
        Assert.Equal(1, registry.Deletions);
    }

    /// <summary>Lo que no es un dominio, o es el de AuraStay, ni siquiera llega al proveedor.</summary>
    [Theory]
    [InlineData("hola@hotel.mx")]
    [InlineData("correo.aurastay.com")]
    public async Task Bad_domains_never_reach_the_provider(string domain)
    {
        var registry = new Registry();
        await using var db = database.CreateContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Settings(db, registry).ConnectDomainAsync(domain));
        Assert.Equal(0, registry.Creations);
    }

    private string Address(string who) => $"{who}.{_run}@example.com";

    private static EmailContent Content() => new("Asunto", "<p>Hola</p>", "Hola");

    private static string Notice(string type, string id, string? bounce = null) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            type,
            data = bounce is null ? (object)new { email_id = id } : new { email_id = id, bounce = new { type = bounce } }
        });

    private static IOptions<EmailOptions> Options() =>
        Microsoft.Extensions.Options.Options.Create(new EmailOptions { PlatformDomain = Platform, PublicBaseUrl = "https://panel.aura.mx" });

    private EmailOutbox Outbox() => new(new SqlContextFactory(database), Options(), _time, NullLogger<EmailOutbox>.Instance);

    private EmailDispatcher Dispatcher(AppDbContext db, IEmailTransport transport) =>
        new(db, transport, _time, NullLogger<EmailDispatcher>.Instance);

    private PropertyEmailService Settings(AppDbContext db, IEmailDomainRegistry registry) =>
        new(new SqlContextFactory(database), new Tenant(), registry, Options(), _time, AuraStay.Tests.Support.TestGuard.Allow, NullLogger<PropertyEmailService>.Instance);

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }

    private sealed class Transport(EmailSendResult result) : IEmailTransport
    {
        public List<OutgoingEmail> Sent { get; } = [];
        public bool SendsForReal => true;

        public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default)
        {
            Sent.Add(email);
            return Task.FromResult(result);
        }
    }

    private sealed class Sequence(params string[] ids) : IEmailTransport
    {
        private int _next;
        public bool SendsForReal => true;

        public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default) =>
            Task.FromResult(EmailSendResult.Sent(ids[_next++]));
    }

    private sealed class Registry : IEmailDomainRegistry
    {
        public string Status { get; set; } = "not_started";
        public int Creations { get; private set; }
        public int Verifications { get; private set; }
        public int Deletions { get; private set; }
        public bool IsConfigured => true;

        public Task<ProviderDomain> CreateAsync(string domain, CancellationToken ct = default)
        {
            Creations++;
            return Task.FromResult(Domain(domain));
        }

        public Task<ProviderDomain> GetAsync(string id, CancellationToken ct = default) => Task.FromResult(Domain("x"));

        public Task VerifyAsync(string id, CancellationToken ct = default)
        {
            Verifications++;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(string id, CancellationToken ct = default)
        {
            Deletions++;
            return Task.CompletedTask;
        }

        private ProviderDomain Domain(string name) => new("d_test", name, Status,
        [
            new("SPF", "TXT", "send", "v=spf1 include:amazonses.com ~all", null, Status),
            new("DKIM", "TXT", "resend._domainkey", "p=MIGf", null, Status)
        ]);
    }
}
