using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Tests.Support.Fixtures;
using System.Transactions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Una base de SQL Server de verdad, creada para la corrida y borrada al final.
/// </summary>
public sealed class SqlTestDatabase : IAsyncLifetime
{
    /// <summary>Variable de entorno que apunta a otro servidor.</summary>
    public const string ServerVariable = "AURASTAY_TEST_SQL";

    private const string LocalDb =
        @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    public string ConnectionString { get; }

    public SqlTestDatabase()
    {
        var server = Environment.GetEnvironmentVariable(ServerVariable);

        ConnectionString = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? LocalDb : server)
        {
            InitialCatalog = $"AuraStay_Tests_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..48]
        }.ConnectionString;
    }

    /// <summary>
    /// Un contexto nuevo, sin filtro de propiedad, con los interceptores que
    /// pida la prueba.
    /// </summary>
    public AppDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
            .AddInterceptors(new SecurityStampInterceptor(NullLogger<SecurityStampInterceptor>.Instance))
            .AddInterceptors(interceptors)
            .Options;

        return new AppDbContext(options, new SystemTenantContext());
    }

    /// <summary>
    /// Deshace al terminar la prueba todo lo que escriban los servicios. No sirve con los que abren su propia transacción.
    /// </summary>
    public static TransactionScope Rollback() =>
        new(TransactionScopeOption.RequiresNew, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);

    public async Task InitializeAsync()
    {
        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
        }

        var services = new ServiceCollection()
            .AddLogging(b => b.SetMinimumLevel(LogLevel.Warning))
            .AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider())
            .AddScoped(_ => CreateContext())
            .BuildServiceProvider();

        await using (services)
        {
            await using var scope = services.CreateAsyncScope();
            await DatabaseSeeder.RunAsync(scope.ServiceProvider);
        }
    }

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}

/// <summary>
/// Las clases que usan la base comparten una sola y no corren a la vez.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlCollection : ICollectionFixture<SqlTestDatabase>
{
    public const string Name = "SQL Server";
}
