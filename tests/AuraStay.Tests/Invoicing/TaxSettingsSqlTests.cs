using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Invoicing;

public sealed partial class InvoiceServiceSqlTests
{
    /// <summary>Los impuestos se guardan sin tocar los datos fiscales, y la factura los toma de ahí.</summary>
    [Fact]
    public async Task Taxes_are_saved_for_new_sales_and_reach_the_billing_data()
    {
        var before = await Taxes().GetAsync();
        try
        {
            await Taxes().SaveAsync(before with { LodgingTaxMode = LodgingTaxMode.Added, LodgingTaxPercent = 3.5m, LodgingTaxLaw = " Artículo 162 ", MealsPerGuestNight = 150m });

            var saved = await Taxes().GetAsync();
            var billing = await Billing().GetAsync();
            Assert.Equal((16m, 3.5m, "Artículo 162", 150m), (saved.Vat, saved.LodgingTaxPercent, saved.LodgingTaxLaw, saved.MealsPerGuestNight));
            Assert.Equal(("EKU9003173C9", 3.5m, true), (billing.TaxId, billing.Rates.LodgingTax, billing.IsReady));

            await Taxes().SaveAsync(saved with { Sells = BusinessSales.Restaurant });
            var table = await Taxes().GetAsync();
            Assert.Equal((LodgingTaxMode.None, 0m, null), (table.LodgingTaxMode, table.LodgingTaxPercent, table.MealsPerGuestNight));
        }
        finally { await Taxes().SaveAsync(before); }
    }

    /// <summary>El paso de las reglas solo se marca con los impuestos completos, y el de prueba con una factura preparada.</summary>
    [Fact]
    public async Task The_setup_steps_follow_what_is_saved()
    {
        var start = await Billing().GetAsync();
        Assert.Equal((true, false), (start.HasRules, start.HasInvoices));

        await using var db = database.CreateContext();
        var properties = db.Properties.IgnoreQueryFilters().Where(p => p.Id == SeedIds.Property);
        await properties.ExecuteUpdateAsync(s => s.SetProperty(p => p.LodgingTaxMode, LodgingTaxMode.Added).SetProperty(p => p.LodgingTaxPercent, 3m));
        try
        {
            var missing = await Billing().GetAsync();
            Assert.Equal((true, false), (missing.IsReady, missing.HasRules));
            Assert.NotNull(missing.TaxProblem);
        }
        finally { await properties.ExecuteUpdateAsync(s => s.SetProperty(p => p.LodgingTaxMode, LodgingTaxMode.None).SetProperty(p => p.LodgingTaxPercent, 0m)); }

        await Service().PrepareAsync(await DraftAsync());
        Assert.True((await Billing().GetAsync()).HasInvoices);
    }

    /// <summary>Con la tasa de la frontera guardada, los datos del negocio no se pueden mudar fuera de la franja.</summary>
    [Fact]
    public async Task The_border_rate_ties_the_business_to_its_postal_code()
    {
        var before = await Taxes().GetAsync();
        try
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => Taxes().SaveAsync(before with { Vat = 8m, BorderNotice = true }));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Taxes().SaveAsync(before with { Vat = 8m, PostalCode = "22000" }));
            await Taxes().SaveAsync(before with { Vat = 8m, PostalCode = "22000", BorderNotice = true });

            var billing = await Billing().GetAsync();
            Assert.Equal(("22000", 8m, true), (billing.PostalCode, billing.Rates.Vat, billing.IsReady));
            await Assert.ThrowsAsync<InvalidOperationException>(() => Billing().SaveAsync(billing with { PostalCode = "06700" }));
        }
        finally { await Taxes().SaveAsync(before); }
    }

    /// <summary>Se pueden guardar antes de tener RFC, y solo los cambia quien edita Propiedad.</summary>
    [Fact]
    public async Task Taxes_do_not_need_a_tax_id_and_need_permission()
    {
        await using (var db = database.CreateContext())
            await db.PropertyBilling.IgnoreQueryFilters().Where(b => b.PropertyId == SeedIds.Property).ExecuteDeleteAsync();

        var taxes = await Taxes().GetAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Taxes(signedIn: false).SaveAsync(taxes with { PostalCode = "06700" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Taxes().SaveAsync(taxes with { Country = "UY", PostalCode = "06700" }));
        await Taxes().SaveAsync(taxes with { PostalCode = "06700" });

        Assert.Equal("06700", (await Taxes().GetAsync()).PostalCode);
        Assert.False((await Billing().GetAsync()).IsReady);
    }

    /// <summary>La noche que revende la plataforma deja de estar por facturar; con la plataforma apagada vuelve.</summary>
    [Fact]
    public async Task A_resold_stay_is_not_invoiced_by_the_hotel()
    {
        await ChangeStayAsync(b => b.Source = BookingSource.Expedia);
        var before = await Taxes().GetAsync();
        try
        {
            Assert.Contains((await Service().BoardAsync()).Accounts, a => a.Id == _booking);

            await Taxes().SaveAsync(before with { Platforms = before.Platforms.With(BookingSource.Expedia, new(true, PlatformCollection.Resale)) });
            Assert.DoesNotContain((await Service().BoardAsync()).Accounts, a => a.Id == _booking);

            await Taxes().SaveAsync(before with { Platforms = before.Platforms.With(BookingSource.Expedia, new(true, PlatformCollection.Platform, true)) });
            var saved = await Taxes().GetAsync();
            Assert.True(saved.Platforms.Expedia.CoversLodgingTax);
            Assert.Contains((await Service().BoardAsync()).Accounts, a => a.Id == _booking);

            await Taxes().SaveAsync(saved with { Platforms = saved.Platforms.With(BookingSource.Expedia, new(true, PlatformCollection.Hotel, true)) });
            Assert.False((await Taxes().GetAsync()).Platforms.Expedia.PaysLodgingTax);
        }
        finally { await Taxes().SaveAsync(before); }
        Assert.Equal(SalesPlatforms.None, (await Taxes().GetAsync()).Platforms);
    }

    private TaxSettingsService Taxes(bool signedIn = true) => new(new SqlContextFactory(database), Access(signedIn), _countries, NullLogger<TaxSettingsService>.Instance);
}
