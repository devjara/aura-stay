using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Admin;

/// <summary>
/// La ficha de acceso contra SQL Server: quién la abre, qué excepciones enseña y qué caja.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class StaffCardSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => CleanAsync();
    public Task DisposeAsync() => CleanAsync();

    /// <summary>
    /// Recepción ve su propia ficha como «Mi actividad», sin poder darse excepciones ni fijarse el fondo.
    /// </summary>
    [Fact]
    public async Task Anyone_opens_their_own_card()
    {
        var card = await Service(SeedIds.Reception, UserRole.Staff).GetAsync(SeedIds.Reception);

        Assert.True(card.IsSelf);
        Assert.False(card.CanGrant);
        Assert.False(card.CanSetFloat);
        Assert.False(card.AllAccess);
        Assert.Equal("Recepción", card.RoleName);
    }

    [Fact]
    public async Task Without_user_management_nobody_opens_someone_elses_card()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Service(SeedIds.Reception, UserRole.Staff).GetAsync(SeedIds.Management));

        Assert.Equal(StaffCardService.NotAllowedMessage, error.Message);
    }

    /// <summary>
    /// Gerencia ve la excepción encima del perfil, con quién la dio, y puede darla o quitarla.
    /// </summary>
    [Fact]
    public async Task An_exception_shows_over_the_profile()
    {
        await using (var db = database.CreateContext())
        {
            db.UserAccessExceptions.Add(new E.UserAccessException
            {
                UserId = SeedIds.Reception, PropertyId = SeedIds.Property, Module = ModuleAccess.Restaurant,
                CanView = true, Reason = "Cubre el restaurante", GrantedByUserId = SeedIds.Management,
                GrantedByName = "Gerencia", CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var card = await Service(SeedIds.Management, UserRole.Admin).GetAsync(SeedIds.Reception);
        var restaurant = card.Modules.Single(m => m.Key == ModuleAccess.Restaurant);

        Assert.False(card.IsSelf);
        Assert.True(card.CanGrant);
        Assert.True(card.CanSetFloat);
        Assert.Equal(1, card.ActiveExceptions);
        Assert.Equal("Gerencia", card.Exceptions.Single().GrantedByName);
        Assert.Equal("Sin acceso", restaurant.ProfileLevel);
        Assert.True(restaurant.EffectiveView);
        Assert.True(restaurant.FromException);
    }

    /// <summary>El Administrador tiene todo: su ficha no lleva excepciones que dar.</summary>
    [Fact]
    public async Task The_admin_card_has_full_access_and_no_exceptions_to_give()
    {
        var card = await Service(SeedIds.Management, UserRole.Admin).GetAsync(SeedIds.Management);

        Assert.True(card.AllAccess);
        Assert.True(card.IsSelf);
        Assert.False(card.CanGrant);
        Assert.False(card.CanSetFloat);
        Assert.Empty(card.Modules);
    }

    [Fact]
    public async Task An_open_box_shows_on_the_card_and_in_todays_activity()
    {
        await TestCashBoxes.EnsureOpenAsync(database, SeedIds.Reception, 700m);

        var card = await Service(SeedIds.Management, UserRole.Admin).GetAsync(SeedIds.Reception);

        Assert.True(card.Money.BoxOpen);
        Assert.Contains(card.Today, a => a.Text == "Abrió su caja" && a.Amount == 700m);
    }

    /// <summary>
    /// Con fondo propio la ficha enseña el suyo; sin él, el del hotel.
    /// </summary>
    [Fact]
    public async Task The_card_shows_the_own_float_else_the_hotel_default()
    {
        var service = Service(SeedIds.Management, UserRole.Admin);
        var before = await service.GetAsync(SeedIds.Reception);

        Assert.Null(before.Cash.OwnFloat);
        Assert.Equal(before.Cash.DefaultFloat, before.Cash.Float);

        await SetFloatAsync(750m);
        var after = await service.GetAsync(SeedIds.Reception);

        Assert.Equal(750m, after.Cash.OwnFloat);
        Assert.Equal(750m, after.Cash.Float);
    }

    private async Task CleanAsync()
    {
        await TestCashBoxes.CloseAllAsync(database);
        await SetFloatAsync(null);

        await using var db = database.CreateContext();
        await db.UserAccessExceptions.IgnoreQueryFilters().Where(x => x.UserId == SeedIds.Reception).ExecuteDeleteAsync();
    }

    private async Task SetFloatAsync(decimal? amount)
    {
        await using var db = database.CreateContext();
        await db.Users.IgnoreQueryFilters().Where(u => u.Id == SeedIds.Reception)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.CashFloat, amount));
    }

    private StaffCardService Service(Guid actor, UserRole role)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, actor.ToString()),
            new Claim(ClaimTypes.Role, role.ToString())
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();

        return new StaffCardService(new SqlContextFactory(database), new Tenant(), new SessionUser(principal), principal,
            new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), TimeProvider.System);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
