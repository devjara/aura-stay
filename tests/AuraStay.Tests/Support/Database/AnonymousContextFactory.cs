using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Contextos sin propiedad en sesión, como los de una página pública. Los de <see cref="SqlContextFactory"/> lo ven todo y no notarían un filtro olvidado.
/// </summary>
public sealed class AnonymousContextFactory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(database.ConnectionString).Options, new Nobody());

    private sealed class Nobody : ITenantContext
    {
        public Guid? PropertyId => null;
        public bool IsSuperAdmin => false;
    }
}
