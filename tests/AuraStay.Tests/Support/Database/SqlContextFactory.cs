using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Una fábrica de contextos sobre la base de pruebas: cada llamada da un contexto nuevo, como en la aplicación, con los interceptores que pida la prueba.
/// </summary>
public sealed class SqlContextFactory(SqlTestDatabase database, params IInterceptor[] interceptors) : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext() => database.CreateContext(interceptors);
}
