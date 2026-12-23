using AuraStay.Tests.Support.Fixtures;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Web.Common.Persistence.Setup;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// <c>--setup</c> contra una base nueva y vacía, la suya propia.
/// </summary>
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
