using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Properties.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Properties;

/// <summary>
/// La nomenclatura de reservas guardada desde Propiedad, y lo que la base ya no admite.
/// </summary>
[Collection("SQL Server")]
public class PropertyBookingCodeSqlTests(SqlTestDatabase database)
{
    [Fact]
    public async Task The_nomenclature_is_saved_and_read_back()
    {
        using var rollback = SqlTestDatabase.Rollback();
        var service = Service();
        var draft = await DraftAsync(service, new("CAB", false));

        var result = await service.SaveAsync(draft);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(new BookingCodeFormat("CAB", false), (await service.GetAsync())!.BookingCodes);
    }

    /// <summary>El servidor no se fía del formulario.</summary>
    [Theory]
    [InlineData("SRV", "pedidos")]
    [InlineData("A", "2 a 5")]
    [InlineData("a-b", "2 a 5")]
    public async Task Letters_that_do_not_work_are_not_saved(string letters, string reason)
    {
        var service = Service();
        var before = (await service.GetAsync())!.BookingCodes;

        var result = await service.SaveAsync(await DraftAsync(service, new(letters, true)));

        Assert.False(result.Ok);
        Assert.Contains(reason, result.Error);
        Assert.Equal(before, (await service.GetAsync())!.BookingCodes);
    }

    /// <summary>
    /// Con web propia se apaga el CMS y nada más; al volver a la de AuraStay se enciende, y cada cambio queda en la bitácora.
    /// </summary>
    [Fact]
    public async Task An_own_website_turns_off_only_the_cms_and_can_be_undone()
    {
        using var rollback = SqlTestDatabase.Rollback();
        var service = Service();
        var draft = await DraftAsync(service, (await service.GetAsync())!.BookingCodes);

        var own = await service.SaveAsync(draft with { OwnWebsite = true, WebsiteUrl = " https://www.hotel.example " });

        Assert.True(own.Ok, own.Error);
        Assert.True(own.Settings!.OwnWebsite);
        Assert.Equal("https://www.hotel.example", own.Settings.WebsiteUrl);
        await using var db = database.CreateContext();
        Assert.Equal([ModuleAccess.Cms], await PropertyModuleCache.LoadOffAsync(db, SeedIds.Property));

        var back = await service.SaveAsync(draft with { OwnWebsite = false });

        Assert.False(back.Settings!.OwnWebsite);
        Assert.Equal("https://www.hotel.example", back.Settings.WebsiteUrl);
        Assert.Equal(draft.ThemeKey, back.Settings.ThemeKey);
        Assert.Empty(await PropertyModuleCache.LoadOffAsync(db, SeedIds.Property));
        Assert.Equal(2, await db.AuditEntries.CountAsync(a => a.PropertyId == SeedIds.Property && a.Module == ModuleAccess.Cms));
    }

    /// <summary>La dirección se abre desde la pantalla: solo sirve una web de verdad.</summary>
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("www.hotel.example")]
    [InlineData("https://hotel")]
    public async Task An_unusable_website_address_is_not_saved(string url)
    {
        var service = Service();
        var draft = await DraftAsync(service, (await service.GetAsync())!.BookingCodes);

        var result = await service.SaveAsync(draft with { OwnWebsite = true, WebsiteUrl = url });

        Assert.False(result.Ok);
        Assert.Contains("Sitio web", result.Error);
        Assert.False((await service.GetAsync())!.OwnWebsite);
    }

    [Theory]
    [InlineData("UPDATE core.Properties SET BookingCodeLetters = 'a-b'", "CK_Properties_BookingCodeLetters")]
    [InlineData("UPDATE core.Properties SET BookingCodeLetters = 'A'", "CK_Properties_BookingCodeLetters")]
    [InlineData("UPDATE TOP (1) core.Bookings SET PaidAmount = -1", "CK_Bookings_Amounts")]
    [InlineData("UPDATE TOP (1) core.Bookings SET TotalAmount = -1", "CK_Bookings_Amounts")]
    [InlineData("UPDATE TOP (1) core.Payments SET Amount = 0", "CK_Payments_Amount")]
    public async Task The_database_rejects_values_out_of_range(string sql, string constraint)
    {
        await using var db = database.CreateContext();

        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(sql));

        Assert.Contains(constraint, error.Message);
    }

    private static async Task<PropertyDraft> DraftAsync(PropertyService service, BookingCodeFormat codes)
    {
        var s = (await service.GetAsync())!;
        return new(s.Name, s.Slug, s.ThemeKey, s.Currency, s.Language, s.CheckInTime, s.CheckOutTime, s.TaxRatePercent,
            s.DepositPercent, s.WhatsAppEnabled, s.WhatsAppNumber, codes, s.LongStayMinNights, s.LongStayPercent);
    }

    private PropertyService Service()
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
            new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
        ], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var scopes = new ServiceCollection().AddScoped(_ => database.CreateContext()).BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();

        return new PropertyService(new SqlContextFactory(database), new Tenant(), NullLogger<PropertyService>.Instance,
            principal, new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance),
            new PropertyModuleCache(scopes, NullLogger<PropertyModuleCache>.Instance));
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
