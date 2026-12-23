using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using Xunit;

namespace AuraStay.Tests.Admin;

/// <summary>
/// Las reglas puras de la ficha de acceso: cómo queda cada módulo, cómo se lee un cobro y qué fondo se acepta.
/// </summary>
public class StaffCardRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc);

    private static Dictionary<string, (bool View, bool Edit, bool Critical)> Reception() => new()
    {
        [ModuleAccess.Bookings] = (true, true, false),
        [ModuleAccess.Payments] = (true, true, false)
    };

    private static AccessExceptionRow Exception(string module, bool view, bool edit = false, bool critical = false, DateTime? expires = null) =>
        new(module, view, edit, critical, "Cubre el restaurante", "Gerencia", Now.AddDays(-1), expires);

    [Fact]
    public void Every_module_is_listed_with_its_profile_level()
    {
        var modules = StaffCardRules.Modules(Reception(), [], Now);

        Assert.Equal(ModuleAccess.Keys.Count, modules.Count);
        Assert.Equal("Ver y editar", modules.Single(m => m.Key == ModuleAccess.Payments).ProfileLevel);
        Assert.Equal("Sin acceso", modules.Single(m => m.Key == ModuleAccess.Restaurant).EffectiveLevel);
        Assert.DoesNotContain(modules, m => m.FromException);
    }

    /// <summary>
    /// La ficha enseña el antes y el después: el perfil no da Restaurante, la excepción sí.
    /// </summary>
    [Fact]
    public void An_exception_shows_the_profile_level_and_the_resulting_one()
    {
        var modules = StaffCardRules.Modules(Reception(), [Exception(ModuleAccess.Restaurant, view: true)], Now);
        var restaurant = modules.Single(m => m.Key == ModuleAccess.Restaurant);

        Assert.Equal("Sin acceso", restaurant.ProfileLevel);
        Assert.Equal("Ver", restaurant.EffectiveLevel);
        Assert.True(restaurant.EffectiveView);
        Assert.True(restaurant.FromException);
    }

    [Fact]
    public void An_exception_without_view_takes_the_module_away()
    {
        var payments = StaffCardRules.Modules(Reception(), [Exception(ModuleAccess.Payments, view: false)], Now)
            .Single(m => m.Key == ModuleAccess.Payments);

        Assert.Equal("Ver y editar", payments.ProfileLevel);
        Assert.Equal("Sin acceso", payments.EffectiveLevel);
        Assert.False(payments.EffectiveView);
        Assert.True(payments.FromException);
    }

    /// <summary>Una excepción vencida se queda en la lista de la ficha, pero ya no cambia nada.</summary>
    [Fact]
    public void An_expired_exception_changes_nothing()
    {
        var restaurant = StaffCardRules.Modules(Reception(), [Exception(ModuleAccess.Restaurant, view: true, expires: Now.AddMinutes(-1))], Now)
            .Single(m => m.Key == ModuleAccess.Restaurant);

        Assert.False(restaurant.EffectiveView);
        Assert.False(restaurant.FromException);
    }

    [Theory]
    [InlineData(false, false, false, "Sin acceso")]
    [InlineData(true, false, false, "Ver")]
    [InlineData(true, true, false, "Ver y editar")]
    [InlineData(true, true, true, "Además, acciones críticas")]
    public void Levels_read_the_way_the_dialog_offers_them(bool view, bool edit, bool critical, string expected) =>
        Assert.Equal(expected, StaffCardRules.Level((view, edit, critical)));

    [Fact]
    public void A_payment_reads_as_what_booking_and_how()
    {
        Assert.Equal("Saldo · BK-1042 · efectivo", StaffCardRules.PaymentText(PaymentType.Balance, PaymentProvider.Cash, PaymentStatus.Succeeded, "BK-1042"));
        Assert.Equal("Reembolso · terminal", StaffCardRules.PaymentText(PaymentType.Refund, PaymentProvider.PosTerminal, PaymentStatus.Succeeded, null));
        Assert.Equal("Anticipo · BK-1 · transferencia · no pasó", StaffCardRules.PaymentText(PaymentType.Deposit, PaymentProvider.Transfer, PaymentStatus.Failed, "BK-1"));
    }

    /// <summary>Sin importe, la persona vuelve al fondo del hotel.</summary>
    [Fact]
    public void An_empty_float_means_the_hotel_default()
    {
        Assert.Null(StaffCardRules.NormalizeFloat(null));
        Assert.Equal(750m, StaffCardRules.NormalizeFloat(750m));
        Assert.Equal(0m, StaffCardRules.NormalizeFloat(0m));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1000000.01)]
    [InlineData(10.555)]
    public void A_float_out_of_range_is_refused(double amount)
    {
        var error = Assert.Throws<InvalidOperationException>(() => StaffCardRules.NormalizeFloat((decimal)amount));
        Assert.Equal(StaffCardRules.FloatMessage, error.Message);
    }
}
