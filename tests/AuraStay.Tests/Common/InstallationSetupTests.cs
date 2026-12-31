using AuraStay.Invoicing.Models;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Web.Common.Persistence.Setup;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// <c>--setup</c> contra una base nueva y vacía, la suya propia.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class InstallationSetupSqlTests : IAsyncLifetime
{
    private readonly string _connectionString = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable(SqlTestDatabase.ServerVariable) is { Length: > 0 } server
            ? server
            : @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true")
    {
        InitialCatalog = $"AuraStay_Setup_{Guid.NewGuid():N}"[..40]
    }.ConnectionString;

    private AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(_connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
            .AddInterceptors(new SecurityStampInterceptor(NullLogger<SecurityStampInterceptor>.Instance))
            .Options,
        new SystemTenantContext());

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// Una base vacía sale con lo justo para entrar: la propiedad, el rol
    /// protegido, los perfiles de partida, el administrador con ese rol y el usuario de sistema con su
    /// id fijo, que la importación iCal necesita. Ni una reserva ni una
    /// unidad: es la base de un cliente nuevo, no la de pruebas.
    /// </summary>
    [Fact]
    public async Task An_empty_database_gets_only_what_is_needed_to_sign_in()
    {
        await using (var db = CreateContext())
        {
            var outcome = await InstallationSetup.RunAsync(db, "Cabañas El Mirador", " Admin@Mirador.test ", TimeProvider.System);
            Assert.Equal(InstallationSetup.Outcome.Installed, outcome);
        }

        await using var read = CreateContext();
        var property = await read.Properties.SingleAsync();
        var role = await read.AccessRoles.SingleAsync(r => r.IsSystem);
        var profiles = await read.AccessRoles.Include(r => r.Grants).Where(r => !r.IsSystem).ToListAsync();
        var admin = await read.Users.SingleAsync(u => u.Role == UserRole.Admin);
        var system = await read.Users.SingleAsync(u => u.Id == SeedIds.SystemUser);

        Assert.Equal(AuraStay.Web.Common.Security.RoleTemplates.All.Select(t => t.Name).Order(), profiles.Select(p => p.Name).Order());
        Assert.All(profiles, p => Assert.NotEmpty(p.Grants));
        Assert.Equal("Cabañas El Mirador", property.Name);
        Assert.Equal("cabanas-el-mirador", property.Slug);
        Assert.Equal("MIR", property.BookingCodeLetters);
        Assert.True(property.BookingCodeWithYear);
        Assert.True(role.IsSystem);
        Assert.Equal("admin@mirador.test", admin.Email);
        Assert.Equal(role.Id, admin.AccessRoleId);
        Assert.Equal(property.Id, admin.PropertyId);
        Assert.Null(admin.PasswordHash);
        Assert.False(system.IsActive);
        Assert.Equal(2, await read.Users.CountAsync());
        Assert.Equal(0, await read.Units.CountAsync());
        Assert.Equal(0, await read.Bookings.CountAsync());
    }

    /// <summary>
    /// Una base anterior a la nomenclatura propia: conserva <c>AUR</c> con año, y un pagado en negativo se recalcula
    /// con sus movimientos antes de prohibirlos.
    /// </summary>
    [Fact]
    public async Task Upgrading_keeps_the_old_nomenclature_and_repairs_negative_paid_amounts()
    {
        await using (var db = CreateContext())
        {
            await InstallationSetup.RunAsync(db, "Cabañas El Mirador", "admin@mirador.test", TimeProvider.System);
            var property = await db.Properties.SingleAsync();
            var category = new Category { Id = Guid.CreateVersion7(), PropertyId = property.Id, Name = "Cabaña" };
            var unit = new Unit { Id = Guid.CreateVersion7(), PropertyId = property.Id, UnitCategoryId = category.Id, Name = "Uno", Slug = "uno", MaxAdults = 2 };
            var booking = new Booking
            {
                Id = Guid.CreateVersion7(), PropertyId = property.Id, UnitId = unit.Id, BookingCode = "AUR-2026-0001",
                CheckIn = new(2026, 1, 1), CheckOut = new(2026, 1, 2), Adults = 1, Currency = "MXN"
            };
            db.AddRange(category, unit, booking);
            foreach (var (type, status, amount) in new[]
                     {
                         (PaymentType.Deposit, PaymentStatus.Refunded, 2000m), (PaymentType.Refund, PaymentStatus.Succeeded, 2000m),
                         (PaymentType.Balance, PaymentStatus.Succeeded, 500m), (PaymentType.Balance, PaymentStatus.Failed, 900m)
                     })
                db.Add(new Payment
                {
                    Id = Guid.CreateVersion7(), PropertyId = property.Id, BookingId = booking.Id, PaymentType = type,
                    Status = status, Amount = amount, Currency = "MXN", PaidAtUtc = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            await db.GetService<IMigrator>().MigrateAsync("CatalogCategories");
            await db.Database.ExecuteSqlRawAsync("UPDATE core.Bookings SET PaidAmount = -2000");
        }

        await using (var db = CreateContext())
            await db.Database.MigrateAsync();

        await using var read = CreateContext();
        var upgraded = await read.Properties.SingleAsync();
        Assert.Equal("AUR", upgraded.BookingCodeLetters);
        Assert.True(upgraded.BookingCodeWithYear);
        Assert.Equal(500m, (await read.Bookings.IgnoreQueryFilters().SingleAsync()).PaidAmount);
    }

    /// <summary>
    /// Cada reserva recupera la tasa con la que se cobró, aunque el negocio ya la haya cambiado, y las facturas conservan sus importes al subir y al deshacer.
    /// </summary>
    [Fact]
    public async Task Upgrading_recovers_the_rate_of_each_tax()
    {
        var invoice = Guid.CreateVersion7();
        await using (var db = CreateContext())
        {
            await InstallationSetup.RunAsync(db, "Cabañas El Mirador", "admin@mirador.test", TimeProvider.System);
            var property = await db.Properties.SingleAsync();
            var category = new Category { Id = Guid.CreateVersion7(), PropertyId = property.Id, Name = "Cabaña" };
            var unit = new Unit { Id = Guid.CreateVersion7(), PropertyId = property.Id, UnitCategoryId = category.Id, Name = "Uno", Slug = "uno", MaxAdults = 2 };
            db.AddRange(category, unit);
            foreach (var (code, net, vat, lodgingTax) in new[] { ("A", 10.03m, 1.60m, 0.30m), ("B", 1000m, 80m, 0m), ("C", 1000m, 123.45m, 0m) })
                db.Add(new Booking
                {
                    Id = Guid.CreateVersion7(), PropertyId = property.Id, UnitId = unit.Id, BookingCode = code, CheckIn = new(2026, 1, 1), CheckOut = new(2026, 1, 2),
                    Adults = 1, Currency = "MXN", SubtotalAmount = net, TaxAmount = vat, LodgingTaxAmount = lodgingTax, TotalAmount = net + vat + lodgingTax
                });
            db.Add(new Invoice
            {
                Id = invoice, PropertyId = property.Id, Type = InvoiceType.Global, Status = InvoiceStatus.Prepared, Period = InvoicePeriod.Day, PeriodFrom = new(2026, 1, 1), PeriodTo = new(2026, 1, 1),
                Country = "MX", Currency = "MXN", NetAmount = 10.03m, VatAmount = 1.60m, LodgingTaxAmount = 0.30m, TotalAmount = 11.93m, CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            await db.GetService<IMigrator>().MigrateAsync("InvoiceAddendas");
            await db.Database.ExecuteSqlAsync($"INSERT INTO core.InvoiceLines (InvoiceId, Position, Kind, Description, NetAmount, VatAmount, LodgingTaxAmount) VALUES ({invoice}, 0, 'lodging', 'Hospedaje', 10.03, 1.60, 0.30)");
        }

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
            var rates = await db.Bookings.IgnoreQueryFilters().AsNoTracking().OrderBy(b => b.BookingCode).Select(b => new { b.TaxRatePercent, b.LodgingTaxPercent }).ToListAsync();
            Assert.Equal([(16m, 3m), (8m, 0m), (null, 0m)], rates.Select(r => (r.TaxRatePercent, r.LodgingTaxPercent)));

            var line = await db.InvoiceLines.IgnoreQueryFilters().AsNoTracking().SingleAsync();
            Assert.Equal([(TaxKind.LodgingTax, 3m, 10.03m, 0.30m), (TaxKind.Vat, 16m, 10.03m, 1.60m)],
                line.Taxes.OrderByDescending(t => t.Kind).Select(t => (t.Kind, t.Rate, t.BaseAmount, t.Amount)));

            await db.GetService<IMigrator>().MigrateAsync("InvoiceAddendas");
            Assert.Equal(1.90m, await db.Database.SqlQuery<decimal>($"SELECT VatAmount + LodgingTaxAmount AS Value FROM core.InvoiceLines").SingleAsync());
            await db.Database.MigrateAsync();
        }
    }

    /// <summary>
    /// Los turnos que eran un código fijo pasan a la lista de Categorías con sus días y sus horas, y vuelven igual si se deshace.
    /// </summary>
    [Fact]
    public async Task Upgrading_links_each_shift_to_its_service()
    {
        var venue = Guid.CreateVersion7();
        await using (var db = CreateContext())
        {
            await InstallationSetup.RunAsync(db, "Cabañas El Mirador", "admin@mirador.test", TimeProvider.System);
            var property = await db.Properties.SingleAsync();
            db.Add(new AuraStay.Web.Common.Persistence.Entities.Restaurant { Id = venue, PropertyId = property.Id, Name = "Fogón", CuisineType = "", MaxCapacityPerSlot = 20 });
            await db.SaveChangesAsync();

            await db.GetService<IMigrator>().MigrateAsync("UnitCleaningPermission");
            foreach (var (day, code, open, close) in new[] { (1, "breakfast", "07:00", "11:00"), (1, "lunch", "13:00", "16:30"), (2, "dinner", "19:00", "23:00") })
                await db.Database.ExecuteSqlAsync($"INSERT INTO restaurant.RestaurantSchedules (Id, RestaurantId, DayOfWeek, MealPeriod, OpenTime, CloseTime) VALUES (NEWID(), {venue}, {day}, {code}, {open}, {close})");
        }

        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
            var shifts = await db.RestaurantSchedules.AsNoTracking().Include(s => s.Category).OrderBy(s => s.OpenTime).ToListAsync();
            Assert.Equal([("Desayuno", 1, new TimeOnly(7, 0)), ("Comida", 1, new TimeOnly(13, 0)), ("Cena", 2, new TimeOnly(19, 0))],
                shifts.Select(s => (s.Category!.Name, (int)s.DayOfWeek, s.OpenTime)));

            await db.GetService<IMigrator>().MigrateAsync("UnitCleaningPermission");
            Assert.Equal(["breakfast", "dinner", "lunch"],
                await db.Database.SqlQuery<string>($"SELECT MealPeriod AS Value FROM restaurant.RestaurantSchedules").OrderBy(x => x).ToListAsync());
            await db.Database.MigrateAsync();
        }
    }

    /// <summary>
    /// Correrlo otra vez sobre una base en uso no toca nada: ni crea una
    /// segunda propiedad ni cambia el administrador.
    /// </summary>
    [Fact]
    public async Task Running_it_twice_changes_nothing()
    {
        await using (var db = CreateContext())
            await InstallationSetup.RunAsync(db, "Cabañas El Mirador", "admin@mirador.test", TimeProvider.System);

        await using (var db = CreateContext())
        {
            var outcome = await InstallationSetup.RunAsync(db, "Otro negocio", "otro@negocio.test", TimeProvider.System);
            Assert.Equal(InstallationSetup.Outcome.AlreadyInstalled, outcome);
        }

        await using var read = CreateContext();
        Assert.Equal("Cabañas El Mirador", (await read.Properties.SingleAsync()).Name);
        Assert.False(await read.Users.AnyAsync(u => u.Email == "otro@negocio.test"));
    }
}

/// <summary>Lo de <c>--setup</c> que no necesita base de datos.</summary>
public sealed class InstallationSetupTests
{
    /// <summary>
    /// El nombre corto de la propiedad: minúsculas, sin acentos ni signos y
    /// sin guiones repetidos o en los extremos.
    /// </summary>
    [Theory]
    [InlineData("Cabañas El Mirador", "cabanas-el-mirador")]
    [InlineData("  Hotel   Paraíso & Spa!  ", "hotel-paraiso-spa")]
    [InlineData("Lodge 7", "lodge-7")]
    [InlineData("¡¿!", "")]
    public void The_slug_is_plain_ascii_with_dashes(string name, string expected)
    {
        Assert.Equal(expected, InstallationSetup.SlugFor(name));
    }

    /// <summary>
    /// Un nombre vacío o un correo mal escrito se rechazan antes de tocar la
    /// base: el contexto no llega a abrir conexión.
    /// </summary>
    [Theory]
    [InlineData("", "admin@mirador.test")]
    [InlineData("¡¿!", "admin@mirador.test")]
    [InlineData("Cabañas El Mirador", "admin")]
    [InlineData("Cabañas El Mirador", "admin@mirador")]
    [InlineData("Cabañas El Mirador", "ad min@mirador.test")]
    public async Task Bad_input_is_rejected_before_touching_the_database(string name, string email)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=nowhere.invalid;Database=none;Connect Timeout=1")
            .Options;
        await using var db = new AppDbContext(options, new SystemTenantContext());

        await Assert.ThrowsAsync<ArgumentException>(() => InstallationSetup.RunAsync(db, name, email, TimeProvider.System));
    }
}
