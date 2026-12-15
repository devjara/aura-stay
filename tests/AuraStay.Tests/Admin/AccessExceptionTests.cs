using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using Xunit;

namespace AuraStay.Tests.Admin;

/// <summary>
/// Las excepciones por persona: dan o quitan un módulo encima del perfil, vencen solas y nadie da más de lo que tiene.
/// </summary>
public class AccessExceptionTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static Dictionary<string, (bool View, bool Edit, bool Critical)> Reception() => new()
    {
        [ModuleAccess.Bookings] = (true, true, false),
        [ModuleAccess.Payments] = (true, true, false),
        [ModuleAccess.Reports] = (true, false, false)
    };

    private static AccessExceptionRequest Request(string module = ModuleAccess.Restaurant, bool view = true,
        bool edit = false, bool critical = false, string reason = "Cubre el restaurante los domingos", DateOnly? expires = null) =>
        new(Guid.NewGuid(), module, view, edit, critical, reason, expires);

    [Fact]
    public void An_exception_adds_a_module_the_profile_lacks()
    {
        var result = AccessExceptions.Apply(Reception(),
            [new AccessException(ModuleAccess.Restaurant, true, false, false, null)], Now);

        Assert.Equal((true, false, false), result[ModuleAccess.Restaurant]);
        Assert.Equal((true, true, false), result[ModuleAccess.Bookings]);
    }

    [Fact]
    public void An_exception_without_view_removes_the_module()
    {
        var result = AccessExceptions.Apply(Reception(),
            [new AccessException(ModuleAccess.Reports, false, false, false, null)], Now);

        Assert.False(result.ContainsKey(ModuleAccess.Reports));
        Assert.True(new UserGrants(false, result).Allows(ModuleAccess.Payments, AccessLevel.Edit));
        Assert.False(new UserGrants(false, result).Allows(ModuleAccess.Reports, AccessLevel.View));
    }

    /// <summary>
    /// Sustituye al perfil en ese módulo, también hacia abajo: quitar el editar de Pagos deja solo ver.
    /// </summary>
    [Fact]
    public void An_exception_replaces_the_profile_level_in_its_module()
    {
        var result = AccessExceptions.Apply(Reception(),
            [new AccessException(ModuleAccess.Payments, true, false, false, null)], Now);

        Assert.Equal((true, false, false), result[ModuleAccess.Payments]);
    }

    /// <summary>
    /// Al vencer vuelve sola a lo del perfil, sin que nadie la borre.
    /// </summary>
    [Fact]
    public void An_expired_exception_no_longer_counts()
    {
        var result = AccessExceptions.Apply(Reception(),
        [
            new AccessException(ModuleAccess.Restaurant, true, true, false, Now.AddMinutes(-1)),
            new AccessException(ModuleAccess.Reports, false, false, false, Now)
        ], Now);

        Assert.False(result.ContainsKey(ModuleAccess.Restaurant));
        Assert.True(result.ContainsKey(ModuleAccess.Reports));
    }

    [Fact]
    public void A_future_expiry_still_counts()
    {
        var result = AccessExceptions.Apply(Reception(),
            [new AccessException(ModuleAccess.Restaurant, true, false, false, Now.AddDays(3))], Now);

        Assert.True(result.ContainsKey(ModuleAccess.Restaurant));
    }

    [Fact]
    public void The_profile_itself_is_not_modified()
    {
        var profile = Reception();

        AccessExceptions.Apply(profile, [new AccessException(ModuleAccess.Reports, false, false, false, null)], Now);

        Assert.True(profile.ContainsKey(ModuleAccess.Reports));
    }

    [Fact]
    public void Normalizing_turns_edit_or_critical_into_view_too()
    {
        var clean = StaffAccessRules.NormalizeException(Request(view: false, critical: true), Today);

        Assert.True(clean.View);
        Assert.True(clean.Critical);
        Assert.False(clean.Edit);
    }

    [Fact]
    public void Normalizing_trims_the_reason()
    {
        var clean = StaffAccessRules.NormalizeException(Request(reason: "  En prueba  "), Today);

        Assert.Equal("En prueba", clean.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_exception_needs_a_reason(string reason)
    {
        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.NormalizeException(Request(reason: reason), Today));
    }

    [Fact]
    public void An_unknown_module_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.NormalizeException(Request(module: "casino"), Today));
    }

    [Fact]
    public void An_expiry_today_or_earlier_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.NormalizeException(Request(expires: Today), Today));
        Assert.Equal(Today.AddDays(1), StaffAccessRules.NormalizeException(Request(expires: Today.AddDays(1)), Today).ExpiresOn);
    }

    /// <summary>
    /// Gerencia sin crítico en Restaurante no puede dárselo a nadie.
    /// </summary>
    [Fact]
    public void Nobody_grants_more_than_they_have()
    {
        var manager = new UserGrants(false, new Dictionary<string, (bool, bool, bool)>
        {
            [ModuleAccess.Restaurant] = (true, true, false)
        });

        Assert.Null(StaffAccessRules.CannotGrant(manager, Request(edit: true)));
        Assert.NotNull(StaffAccessRules.CannotGrant(manager, Request(critical: true)));
        Assert.NotNull(StaffAccessRules.CannotGrant(manager, Request(module: ModuleAccess.Payments)));
    }

    [Fact]
    public void Removing_a_module_needs_nothing_from_the_granter()
    {
        Assert.Null(StaffAccessRules.CannotGrant(UserGrants.None, Request(view: false)));
    }

    [Fact]
    public void Full_access_grants_anything()
    {
        Assert.Null(StaffAccessRules.CannotGrant(UserGrants.Everything, Request(module: ModuleAccess.Payments, edit: true, critical: true)));
    }

    [Fact]
    public void An_exception_expires_at_the_end_of_its_day()
    {
        var utc = StaffAccessRules.ExpiresAtUtc(new DateOnly(2027, 1, 31))!.Value;

        Assert.Equal(new DateTime(2027, 2, 1, 0, 0, 0), utc.ToLocalTime());
        Assert.Null(StaffAccessRules.ExpiresAtUtc(null));
    }

    [Theory]
    [InlineData(false, false, false, "sin acceso")]
    [InlineData(true, false, false, "solo ver")]
    [InlineData(true, true, false, "ver y editar")]
    [InlineData(true, true, true, "ver, editar y crítico")]
    public void The_level_reads_in_words(bool view, bool edit, bool critical, string expected)
    {
        Assert.Equal(expected, StaffAccessRules.LevelLabel(view, edit, critical));
    }
}
