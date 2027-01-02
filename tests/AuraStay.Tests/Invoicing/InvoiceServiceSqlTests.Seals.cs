using System.Text;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Invoicing;

/// <summary>El sello del negocio: se guarda cifrado, lo maneja quien diga el negocio y solo firma lo suyo.</summary>
public sealed partial class InvoiceServiceSqlTests
{
    private const string Issuer = "EKU9003173C9";

    private readonly SealVault _vault = new(new EphemeralDataProtectionProvider());

    /// <summary>En la base no se lee nada del sello, y lo que se recupera es lo que se cargó.</summary>
    [Fact]
    public async Task The_seal_is_stored_locked_and_signs_afterwards()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        var (originalCertificate, originalKey) = (certificate.ToArray(), key.ToArray());
        var saved = await Billing().SaveSealAsync(certificate, key, password);

        Assert.True(saved.IsStored);
        Assert.NotNull(saved.StoredBy);
        Assert.All(key.Concat(certificate), b => Assert.Equal(0, b));
        Assert.True((await Billing().GetAsync()).IsSealed);

        await using (var db = database.CreateContext())
        {
            var content = (await db.PropertySeals.IgnoreQueryFilters().SingleAsync(s => s.PropertyId == SeedIds.Property)).Content;
            Assert.Equal(-1, content.AsSpan().IndexOf(originalKey.AsSpan(0, 32)));
            Assert.Equal(-1, content.AsSpan().IndexOf(originalCertificate.AsSpan(0, 32)));
            Assert.Equal(-1, content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(password)));
            Assert.Contains(await db.AuditEntries.IgnoreQueryFilters().Select(a => a.Action).ToListAsync(), a => a.StartsWith("Cargó el sello digital", StringComparison.Ordinal));
        }

        var seal = await Seals().FindAsync(SeedIds.Property, Issuer);
        Assert.Equal(originalCertificate, seal!.Certificate);
        Assert.Equal(originalKey, seal.PrivateKey);
        Assert.Equal(password, seal.Password);

        var invoice = await Service().PrepareAsync(await DraftAsync());
        await new InvoiceStampingService(new SqlContextFactory(database), Access(true), _countries, Seals(), _provider, Sender(), _clock).BeginAsync(invoice.Id);
        Assert.Equal(StampState.Sending, (await StampOfAsync(invoice.Id))!.State);
    }

    /// <summary>Otra propiedad no firma con él aunque escriba el mismo RFC, ni copiando la fila.</summary>
    [Fact]
    public async Task A_seal_only_serves_its_property_and_its_tax_id()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);

        Assert.Null(await Seals().FindAsync(Guid.CreateVersion7(), Issuer));
        Assert.Null(await Seals().FindAsync(SeedIds.Property, "URE180429TM6"));

        await using var db = database.CreateContext();
        var content = (await db.PropertySeals.IgnoreQueryFilters().SingleAsync(s => s.PropertyId == SeedIds.Property)).Content;
        Assert.Null(_vault.Open(Guid.CreateVersion7(), content));
        content[^1] ^= 1;
        Assert.Null(_vault.Open(SeedIds.Property, content));
    }

    /// <summary>Sin las claves del equipo no se abre: la pantalla pide cargarlo otra vez y no se cae.</summary>
    [Fact]
    public async Task Lost_keys_ask_for_the_files_again()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);
        var other = new SealVault(new EphemeralDataProtectionProvider());

        var billing = await new BillingService(new SqlContextFactory(database), Access(true), _countries, other).GetAsync();
        Assert.False(billing.IsSealed);
        Assert.True(billing.IsSealCurrent);
        Assert.Null(await Seals(other).FindAsync(SeedIds.Property, Issuer));
    }

    /// <summary>Uno que no sirve no quita el que ya estaba, y uno nuevo lo cambia sin duplicarlo.</summary>
    [Fact]
    public async Task A_bad_seal_leaves_the_current_one_and_a_good_one_replaces_it()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);

        var (stranger, strangerKey, strangerPassword) = TestSeal.Create("URE180429TM6");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().SaveSealAsync(stranger, strangerKey, strangerPassword));
        Assert.Equal(password, (await Seals().FindAsync(SeedIds.Property, Issuer))!.Password);

        var (next, nextKey, nextPassword) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(next, nextKey, nextPassword);
        Assert.Equal(nextPassword, (await Seals().FindAsync(SeedIds.Property, Issuer))!.Password);
    }

    [Fact]
    public async Task Without_a_session_the_seal_is_untouched()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);

        Assert.False(await Billing(signedIn: false).CanSealAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing(signedIn: false).SaveSealAsync(certificate, key, password));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Billing(signedIn: false).RemoveSealAsync());
        Assert.Null((await Billing().GetAsync()).Seal);
    }

    /// <summary>AuraStay no carga el sello de un cliente ni factura a su nombre, aunque la cuenta tenga una propiedad a la mano.</summary>
    [Fact]
    public async Task The_vendor_account_neither_touches_the_seal_nor_invoices()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);
        var invoice = await Service().PrepareAsync(await DraftAsync());
        var vendor = Access(true, UserRole.SuperAdmin);
        var billing = Billing(role: UserRole.SuperAdmin);
        var stamping = new InvoiceStampingService(new SqlContextFactory(database), vendor, _countries, Seals(), _provider, Sender(), _clock);

        Assert.False(await billing.CanSealAsync());
        var (other, otherKey, otherPassword) = TestSeal.Create(Issuer);
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.SaveSealAsync(other, otherKey, otherPassword));
        await Assert.ThrowsAsync<InvalidOperationException>(() => billing.RemoveSealAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => stamping.BeginAsync(invoice.Id));
        Assert.Null(await StampOfAsync(invoice.Id));
        Assert.Equal(password, (await Seals().FindAsync(SeedIds.Property, Issuer))!.Password);
    }

    /// <summary>El contador entra con su propio perfil: carga el sello y factura. Recepción factura, pero no toca el sello.</summary>
    [Theory]
    [InlineData(RoleTemplates.Accounting, true)]
    [InlineData(RoleTemplates.Reception, false)]
    public async Task The_accountant_profile_handles_the_seal(string profile, bool allowed)
    {
        var (role, person) = (RoleTemplates.All.Single(t => t.Name == profile).ToRole(SeedIds.Property, DateTime.UtcNow), Guid.CreateVersion7());
        role.Name = $"{profile} {person:N}"[..40];
        await using var db = database.CreateContext();
        db.AccessRoles.Add(role);
        db.Users.Add(new E.User { Id = person, PropertyId = SeedIds.Property, AccessRoleId = role.Id, Role = UserRole.Staff, FullName = profile, IsActive = true, UserName = $"{person:N}@x.test", Email = $"{person:N}@x.test",
            NormalizedUserName = $"{person:N}@X.TEST".ToUpperInvariant(), NormalizedEmail = $"{person:N}@X.TEST".ToUpperInvariant(), CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync();
        try
        {
            var service = new BillingService(new SqlContextFactory(database), Access(true, UserRole.Staff, person), _countries, _vault);
            var (certificate, key, password) = TestSeal.Create(Issuer);

            Assert.Equal(allowed, await service.CanSealAsync());
            if (allowed) Assert.Equal(profile, (await service.SaveSealAsync(certificate, key, password)).StoredBy);
            else
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveSealAsync(certificate, key, password));
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveSealAsync());
            }
            await Access(true, UserRole.Staff, person).EditorAsync();
        }
        finally
        {
            await db.PropertySeals.IgnoreQueryFilters().Where(s => s.StoredByUserId == person).ExecuteDeleteAsync();
            await db.PropertyBilling.IgnoreQueryFilters().Where(b => b.SealCheckedByUserId == person).ExecuteUpdateAsync(s => s.SetProperty(b => b.SealCheckedByUserId, (Guid?)null));
            await db.AuditEntries.IgnoreQueryFilters().Where(a => a.ActorUserId == person).ExecuteDeleteAsync();
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == person).ExecuteDeleteAsync();
            await db.AccessRoles.IgnoreQueryFilters().Where(r => r.Id == role.Id).ExecuteDeleteAsync();
        }
    }

    /// <summary>En producción solo firma el sello que cargó el negocio: el de prueba del SAT no aparece aunque su carpeta exista.</summary>
    [Fact]
    public async Task Test_seals_never_sign_outside_development()
    {
        var folder = Directory.CreateTempSubdirectory("seals");
        try
        {
            var (certificate, key, password) = TestSeal.Create(Issuer);
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, $"CSD_{Issuer}.cer"), certificate);
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, $"CSD_{Issuer}.key"), key);
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "Contrasena.txt"), $"clave: {password}");

            Assert.NotNull(await Folder(Environments.Development).FindAsync(Issuer));
            Assert.Null(await Folder(Environments.Production).FindAsync(Issuer));
            Assert.Null(await Folder("UAT").FindAsync(Issuer));
        }
        finally { folder.Delete(recursive: true); }

        TestSealFolder Folder(string environment) => new(Options.Create(new TestSealOptions { Folder = folder.FullName }), _provider, new Host { EnvironmentName = environment });
    }

    [Fact]
    public async Task Removing_the_seal_leaves_nothing_to_sign_with()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);
        await Billing().RemoveSealAsync();
        await Billing().RemoveSealAsync();

        Assert.Null((await Billing().GetAsync()).Seal);
        Assert.Null(await Seals().FindAsync(SeedIds.Property, Issuer));
        await using var db = database.CreateContext();
        Assert.False(await db.PropertySeals.IgnoreQueryFilters().AnyAsync(s => s.PropertyId == SeedIds.Property));
    }

    /// <summary>La solicitud ya se pidió: quitar el sello la dejaría sin firmar.</summary>
    [Fact]
    public async Task The_seal_stays_while_a_cancellation_waits_for_it()
    {
        var (certificate, key, password) = TestSeal.Create(Issuer);
        await Billing().SaveSealAsync(certificate, key, password);
        var invoice = await Service().PrepareAsync(await DraftAsync());

        await using var db = database.CreateContext();
        var waiting = new E.InvoiceCancellation
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, InvoiceId = invoice.Id, Reason = CancelReason.NotDone, State = CancelState.Sending,
            RequestedAtUtc = DateTime.UtcNow, NextAttemptAtUtc = DateTime.UtcNow
        };
        db.InvoiceCancellations.Add(waiting);
        await db.SaveChangesAsync();

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().RemoveSealAsync());
        Assert.Equal(InvoicingTexts.Get("ErrSealInUse"), refused.Message);
        Assert.True((await Billing().GetAsync()).IsSealed);
    }

    private StoredSeals Seals(SealVault? vault = null) => new(new SqlContextFactory(database), vault ?? _vault,
        new TestSealFolder(Options.Create(new TestSealOptions()), _provider, new Host()), NullLogger<StoredSeals>.Instance);

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "AuraStay";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
