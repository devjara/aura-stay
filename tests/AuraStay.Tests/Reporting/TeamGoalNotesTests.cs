using System.Security.Claims;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Reporting;

/// <summary>La nota privada cuando la base no responde.</summary>
public sealed class TeamGoalNotesTests
{
    /// <summary>
    /// Una nota que no se pudo leer no es una nota vacía: tratarla así haría que al guardar se borrara la que ya existe.
    /// </summary>
    [Fact]
    public async Task An_unreadable_note_is_not_an_empty_note()
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
        ], "test"));
        var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var grants = new AccessGrantCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AccessGrantCache>.Instance);
        var state = new TeamGoalsState(
            new StaffGoalService(new StaffGoalStore(new Unreachable()), new FixedProperty(), new SessionUser(principal), principal, grants),
            NullLogger<TeamGoalsState>.Instance);

        await state.LoadAsync();

        Assert.True(state.Access.IsOwner);
        Assert.NotNull(state.Failure);
        Assert.Null(await state.NotesAsync(SeedIds.Reception, new(2026, 12, 1)));
    }

    private sealed class Unreachable : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => throw new TimeoutException("La base no responde.");
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
