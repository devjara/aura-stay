using AuraStay.Invoicing.Contracts;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>Los impuestos del negocio. Es el único lugar donde se cambian.</summary>
public sealed class TaxSettingsService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, ILogger<TaxSettingsService> log)
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public Task<bool> CanEditAsync() => access.AllowsAsync(ModuleAccess.Properties);

    public async Task<TaxProfile> GetAsync(CancellationToken ct = default)
    {
        var propertyId = access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(p => p.Id == propertyId, ct) ?? throw Refused("ErrNoProperty");
        var row = await db.PropertyBilling.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct)
            ?? new E.PropertyBilling { Country = countries.Default.Country };
        var country = countries.Find(row.Country);
        var platforms = await BillingRows.PlatformsAsync(db, propertyId, ct);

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

    /// <summary>Guarda los impuestos para las ventas nuevas. Lo que no aplica a lo que vende el negocio se apaga.</summary>
    public async Task SaveAsync(TaxProfile draft, CancellationToken ct = default)
    {
        var propertyId = await access.BillingEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);

        var property = await db.Properties.FirstOrDefaultAsync(p => p.Id == propertyId, ct) ?? throw Refused("ErrNoProperty");
        var row = await db.PropertyBilling.FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct);
        if (row is null)
            db.PropertyBilling.Add(row = new E.PropertyBilling { PropertyId = propertyId, Country = countries.Default.Country });
        if (row.Country != draft.Country)
            throw Refused("ErrCountryChanged");

        var country = countries.Find(row.Country);
        var clean = draft with
        {
            Rules = country?.Rates,
            PostalCodeLength = country?.Catalog.PostalCodeLength ?? 0,
            PostalCode = draft.PostalCode.Trim(),
            LodgingTaxLaw = InputSanitizer.Text(draft.LodgingTaxLaw) ?? ""
        };
        if (!Enum.IsDefined(clean.Sells) || !Enum.IsDefined(clean.LodgingTaxMode))
            throw Refused("RatesInvalid");
        if (clean.ProblemsOn(Today) is [var problem, ..])
            throw new InvalidOperationException(problem.Message);

        property.TaxRatePercent = clean.Vat;
        property.LodgingTaxMode = clean.ChargesLodgingTax ? clean.LodgingTaxMode : LodgingTaxMode.None;
        property.LodgingTaxPercent = clean.ChargesLodgingTax ? clean.LodgingTaxPercent : 0m;
        property.MealsPerGuestNight = clean.HasLodging ? clean.MealsPerGuestNight : null;

        if (clean.Rules is not null)
            row.PostalCode = clean.PostalCode;
        row.Sells = clean.Sells;
        row.BorderNotice = clean.BorderNotice;
        row.LodgingTaxLaw = clean.ChargesLodgingTax && clean.LodgingTaxLaw.Length > 0 ? clean.LodgingTaxLaw : null;
        (row.UpdatedByUserId, row.UpdatedAtUtc) = (access.UserId, DateTime.UtcNow);

        await SavePlatformsAsync(db, propertyId, clean, ct);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        log.LogInformation("Impuestos guardados: IVA {Vat}%, impuesto de hospedaje {Mode} {LodgingTax}%.", property.TaxRatePercent, property.LodgingTaxMode, property.LodgingTaxPercent);
    }

    /// <summary>Solo queda fila de las que usa. Sin hospedaje no vende por ninguna.</summary>
    private static async Task SavePlatformsAsync(AppDbContext db, Guid propertyId, TaxProfile taxes, CancellationToken ct)
    {
        var rows = await db.PropertyPlatforms.Where(p => p.PropertyId == propertyId).ToListAsync(ct);
        foreach (var source in SalesPlatforms.Sources)
        {
            var terms = taxes.HasLodging ? taxes.Platforms[source] : PlatformTerms.Off;
            if (!Enum.IsDefined(terms.Collection))
                throw Refused("RatesInvalid");
            var row = rows.Find(r => r.Source == source);
            if (!terms.Used)
            {
                if (row is not null) db.PropertyPlatforms.Remove(row);
                continue;
            }
            if (row is null)
                db.PropertyPlatforms.Add(row = new E.PropertyPlatform { PropertyId = propertyId, Source = source });
            (row.Collection, row.PaysLodgingTax) = (terms.Collection, terms.CoversLodgingTax);
        }
    }
}
