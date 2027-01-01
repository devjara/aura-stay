using AuraStay.Web.Features.Invoicing.Stamping.Models;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>De dónde sale el sello de un negocio al firmar.</summary>
public interface ISealSource
{
    /// <summary>El sello de ese identificador fiscal, o nada si no está a la mano.</summary>
    Task<BusinessSeal?> FindAsync(string taxId, CancellationToken ct = default);
}
