using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>Los datos fiscales del negocio, de sus tablas a la pantalla. Los usan los dos slices de Facturación.</summary>
internal static class BillingRows
{
    public const int MaxName = 254;

    public static async Task<BillingProfile> BillingAsync(AppDbContext db, IInvoicingCountries countries, Guid propertyId, CancellationToken ct)
    {
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == propertyId)
            .Select(p => new { p.Name, p.TaxRatePercent, p.LodgingTaxMode, p.LodgingTaxPercent }).FirstOrDefaultAsync(ct) ?? throw Refused("ErrNoProperty");
        var row = await db.PropertyBilling.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct)
            ?? new E.PropertyBilling { Country = countries.Default.Country };
        var platforms = await PlatformsAsync(db, propertyId, ct);
        var rates = new InvoiceRates(property.TaxRatePercent, property.LodgingTaxMode == LodgingTaxMode.None ? 0m : property.LodgingTaxPercent);

        return new BillingProfile(row.Country, row.TaxId, row.LegalName, row.Regime, row.PostalCode, rates)
        {
            PropertyName = property.Name,
            LodgingTaxIncluded = property.LodgingTaxMode == LodgingTaxMode.Included,
            Platforms = platforms,
            Events = row.Events,
            GlobalPeriod = row.GlobalPeriod,
            Seal = row is { SealTaxId: { } owner, SealSerial: { } serial, SealExpiresAtUtc: { } expires, SealCheckedAtUtc: { } read }
                ? new BillingSeal(owner, serial, Local(expires), Local(read)) : null
        }.In(row.Country, countries);
    }

    public static async Task<TaxProfile> TaxesAsync(AppDbContext db, IInvoicingCountries countries, Guid propertyId, CancellationToken ct)
    {
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(p => p.Id == propertyId, ct) ?? throw Refused("ErrNoProperty");
        var row = await db.PropertyBilling.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct)
            ?? new E.PropertyBilling { Country = countries.Default.Country };
        var country = countries.Find(row.Country);
        var platforms = await PlatformsAsync(db, propertyId, ct);

        return new TaxProfile(row.Country, row.PostalCode, property.TaxRatePercent)
        {
            Rules = country?.Rates,
            PostalCodeLength = country?.Catalog.PostalCodeLength ?? 0,
            Sells = row.Sells,
            BorderNotice = row.BorderNotice,
            LodgingTaxMode = property.LodgingTaxMode,
            LodgingTaxPercent = property.LodgingTaxPercent,
            LodgingTaxLaw = row.LodgingTaxLaw ?? "",
            MealsPerGuestNight = property.MealsPerGuestNight,
            Platforms = platforms,
            DepositPercent = property.DepositPercent,
            Currency = property.DefaultCurrency.Trim()
        };
    }

    public static async Task<SalesPlatforms> PlatformsAsync(AppDbContext db, Guid propertyId, CancellationToken ct) =>
        SalesPlatforms.From(await db.PropertyPlatforms.IgnoreQueryFilters().AsNoTracking().Where(p => p.PropertyId == propertyId).ToListAsync(ct));

    public static async Task<BillingProfile> ReadyBillingAsync(AppDbContext db, IInvoicingCountries countries, Guid propertyId, CancellationToken ct) =>
        await BillingAsync(db, countries, propertyId, ct) is { IsReady: true } billing ? billing : throw Refused("ErrSetup");

    /// <summary>El identificador fiscal sin espacios, guiones ni puntos.</summary>
    public static string Compact(string? value) => new([.. (value ?? "").ToUpperInvariant().Where(c => char.IsLetterOrDigit(c) || c == '&')]);

    public static IReadOnlyList<InvoiceExtra> Read(IEnumerable<E.InvoiceExtra>? extras) => [.. (extras ?? []).Select(x => new InvoiceExtra(x.Label, x.Value))];

    /// <summary>Los mismos datos para otra factura: cada una guarda los suyos.</summary>
    public static List<E.InvoiceExtra> Copy(IEnumerable<E.InvoiceExtra>? extras) => [.. (extras ?? []).Select(x => new E.InvoiceExtra { Label = x.Label, Value = x.Value })];

    public static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
}
