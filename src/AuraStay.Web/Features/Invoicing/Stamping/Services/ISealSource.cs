using AuraStay.Web.Features.Invoicing.Settings.Models;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>De dónde sale el sello de un negocio al firmar.</summary>
public interface ISealSource
{
    /// <summary>El sello de esa propiedad con ese identificador fiscal, o nada si no está a la mano.</summary>
    Task<BusinessSeal?> FindAsync(Guid propertyId, string taxId, CancellationToken ct = default);
}
