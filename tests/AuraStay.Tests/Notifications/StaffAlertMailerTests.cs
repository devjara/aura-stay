using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Notifications;

/// <summary>
/// A quién le llega por correo cada aviso: a quien, por su perfil, ve el módulo del tema.
/// </summary>
public sealed class StaffEmailRulesTests
{
    /// <summary>
    /// Cada evento del catálogo tiene su módulo; ninguno cae en el de reserva.
    /// </summary>
    [Fact]
    public void Every_catalog_event_has_its_own_module()
    {
        Assert.All(NotificationCatalog.Events, e =>
        {
            var module = StaffEmailRules.ModuleOf(e.Key);
            Assert.Contains(module, ModuleAccess.Keys);
            Assert.NotEqual(ModuleAccess.Notifications, module);
        });
    }

    [Theory]
    [InlineData("booking.confirmed", ModuleAccess.Bookings)]
    [InlineData("payment.received", ModuleAccess.Payments)]
    [InlineData("invoicing.customer_data", ModuleAccess.Payments)]
    [InlineData("ical.sync_error", ModuleAccess.Ical)]
    [InlineData("events.private_inquiry_created", ModuleAccess.Events)]
    [InlineData("restaurant.reservation_created", ModuleAccess.Restaurant)]
    [InlineData("restaurant.reservation_changed", ModuleAccess.Restaurant)]
    [InlineData("restaurant.order_sent", ModuleAccess.Kitchen)]
    [InlineData("restaurant.order_ready", ModuleAccess.Restaurant)]
    [InlineData("ops.lost_item_found", ModuleAccess.LostProperty)]
    [InlineData("ops.unit_ready", ModuleAccess.Units)]
    [InlineData("local.events", ModuleAccess.Pricing)]
    [InlineData("events.private", ModuleAccess.Events)]
    [InlineData("ops.housekeeping_requested", ModuleAccess.Units)]
    [InlineData("ops.supply_low", ModuleAccess.Supplies)]
    [InlineData("guestcare.message_received", ModuleAccess.Bookings)]
    public void An_event_goes_to_its_topic(string eventKey, string module)
    {
        Assert.Equal(module, StaffEmailRules.ModuleOf(eventKey));
    }

    /// <summary>
    /// Solo quien ve el módulo, y una vez por dirección aunque dos cuentas la compartan.
    /// </summary>
    [Fact]
    public void Only_who_sees_the_module_gets_it_once_per_address()
    {
        var payments = new UserGrants(false, new Dictionary<string, (bool, bool, bool)> { [ModuleAccess.Payments] = (true, false, false) });
        var nothing = UserGrants.None;

        var picked = StaffEmailRules.Pick(
        [
            (new StaffRecipient(Guid.NewGuid(), "Ana", "caja@hotel.mx"), payments),
            (new StaffRecipient(Guid.NewGuid(), "Ana (otra cuenta)", "CAJA@hotel.mx"), payments),
            (new StaffRecipient(Guid.NewGuid(), "Beto", "beto@hotel.mx"), nothing),
            (new StaffRecipient(Guid.NewGuid(), "Gerencia", "gerencia@hotel.mx"), UserGrants.Everything)
        ], ModuleAccess.Payments);

        Assert.Equal(["caja@hotel.mx", "gerencia@hotel.mx"], picked.Select(p => p.Email));
    }

    /// <summary>
    /// Sin dirección pública del panel el correo sale igual, solo que sin botón.
    /// </summary>
    [Fact]
    public void Without_a_public_address_the_alert_has_no_button()
    {
        var brand = new EmailBrand("Aura Beach", null, null);

        var with = EmailTemplates.StaffAlert(brand, "Ana López", "Pago recibido", "Se registró un pago.", "AUR-1", "https://panel.test/pagos", "Pagos");
        var without = EmailTemplates.StaffAlert(brand, "Ana López", "Pago recibido", "Se registró un pago.", "AUR-1", null, "Pagos");

        Assert.Contains("Abrir en el panel", with.Html);
        Assert.DoesNotContain("Abrir en el panel", without.Html);
        Assert.Equal("Pago recibido · AUR-1", without.Subject);
        Assert.Contains("tu perfil ve Pagos", without.Text);
    }
}

/// <summary>
/// Los destinatarios contra SQL Server, con los perfiles reales de la base.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class StaffAlertMailerSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private readonly Guid _noProfile = Guid.CreateVersion7();

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        db.Users.Add(Person(_noProfile, $"sin-perfil-{_noProfile:N}@test.local"));
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == _noProfile).ExecuteDeleteAsync();
    }

    /// <summary>
    /// El administrador lo recibe todo; quien no tiene perfil, nada.
    /// </summary>
    [Fact]
    public async Task The_admin_gets_it_and_people_without_a_profile_do_not()
    {
        await using var db = database.CreateContext();
        var recipients = await StaffMailFixture.Mailer(database).RecipientsAsync(SeedIds.Property, "ical.sync_error");

        Assert.Contains(recipients, r => r.Id == SeedIds.Management);
        Assert.DoesNotContain(recipients, r => r.Id == _noProfile);
        Assert.DoesNotContain(recipients, r => r.Id == SeedIds.SystemUser);
    }

    /// <summary>
    /// La prueba desde Notificaciones va solo a quien la lanza.
    /// </summary>
    [Fact]
    public async Task A_test_goes_only_to_whoever_runs_it()
    {
        await using var db = database.CreateContext();
        var mailer = StaffMailFixture.Mailer(database);

        Assert.Equal([SeedIds.Management], (await mailer.TesterAsync(SeedIds.Property, SeedIds.Management)).Select(r => r.Id));
        Assert.Empty(await mailer.TesterAsync(SeedIds.Property, Guid.NewGuid()));
        Assert.Empty(await mailer.TesterAsync(SeedIds.Property, null));
    }

    private static E.User Person(Guid id, string email)
    {
        var name = email;

        return new E.User
        {
            Id = id,
            PropertyId = SeedIds.Property,
            FullName = $"Prueba {id.ToString()[..8]}",
            Role = UserRole.Staff,
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true
        };
    }
}
