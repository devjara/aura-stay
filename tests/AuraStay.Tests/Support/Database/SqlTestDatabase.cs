using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Interceptors;
using AuraStay.Web.Common.Persistence.Seed;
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
/// <remarks>
/// <para>
/// <b>Por qué SQL Server y no el proveedor en memoria de EF.</b> Lo que estas
/// pruebas tienen que sostener —que un índice único gane una carrera, que un
/// <c>RowVersion</c> rechace un cobro doble, que una transacción no deje medio
/// pedido escrito— lo hace el motor, no EF. El proveedor en memoria no tiene
/// índices únicos, ni <c>rowversion</c>, ni transacciones: las pruebas
/// pasarían y no demostrarían nada.
/// </para>
/// <para>
/// <b>Dónde.</b> Por defecto, LocalDB (<c>(localdb)\MSSQLLocalDB</c>), que viene
/// con Visual Studio y no pide Docker. La variable de entorno
/// <c>AURASTAY_TEST_SQL</c> la sustituye por cualquier otro servidor; el nombre
/// de la base lo pone siempre esta clase, para que dos corridas no se pisen.
/// </para>
/// <para>
/// <b>Qué lleva.</b> Las migraciones del proyecto —las mismas que producción— y
/// la semilla de desarrollo. Que la semilla corra sobre una base recién
/// migrada es, de paso, una prueba que no existía.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// Sin filtro porque los almacenes que se prueban ya llevan la propiedad
    /// explícita —el portal no tiene sesión— y las comprobaciones leen la base
    /// tal cual quedó.
    /// </remarks>
    public AppDbContext CreateContext(params IInterceptor[] interceptors)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "core"))
            .AddInterceptors(new SecurityStampInterceptor(NullLogger<SecurityStampInterceptor>.Instance))
            .AddInterceptors(interceptors)
            .Options;

        return new AppDbContext(options, new SystemTenantContext());
    }

    public async Task InitializeAsync()
    {
        await using (var db = CreateContext())
        {
            await db.Database.MigrateAsync();
        }

        // La semilla pide sus dependencias a un proveedor de servicios, igual
        // que en `--seed`. Se le da lo mínimo.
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
        // Se cierran las conexiones del pool antes de borrar: si no, SQL Server
        // rechaza el DROP porque la base sigue en uso.
        SqlConnection.ClearAllPools();

        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}

/// <summary>
/// Las clases que usan la base comparten una sola y no corren a la vez.
/// </summary>
/// <remarks>
/// Crear la base, migrarla y sembrarla lleva segundos; hacerlo por clase
/// multiplicaría la corrida. Cada prueba crea sus propias reservas para no
/// depender de lo que dejó otra.
/// </remarks>
[CollectionDefinition(Name)]
public sealed class SqlCollection : ICollectionFixture<SqlTestDatabase>
{
    public const string Name = "SQL Server";
}
