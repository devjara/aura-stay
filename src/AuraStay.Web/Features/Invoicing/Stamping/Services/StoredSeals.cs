using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>El sello que cargó el dueño. En desarrollo, si no hay, el de prueba del SAT.</summary>
public sealed class StoredSeals(IDbContextFactory<AppDbContext> dbFactory, SealVault vault, TestSealFolder tests, ILogger<StoredSeals> log) : ISealSource
{
    public async Task<BusinessSeal?> FindAsync(Guid propertyId, string taxId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var content = await db.PropertySeals.IgnoreQueryFilters().Where(s => s.PropertyId == propertyId && s.TaxId == taxId).Select(s => s.Content).FirstOrDefaultAsync(ct);
        if (content is not null && vault.Open(propertyId, content) is { } seal)
            return seal;

        if (content is not null)
            log.LogWarning("El sello de la propiedad {Property} no se puede abrir en este equipo: hay que cargarlo otra vez.", propertyId);
        return await tests.FindAsync(taxId, ct);
    }
}
