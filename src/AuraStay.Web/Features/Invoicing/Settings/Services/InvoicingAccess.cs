using System.Security.Claims;
using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>De qué propiedad son las facturas y qué puede hacer con ellas quien está en sesión.</summary>
public sealed class InvoicingAccess(ITenantContext tenant, SessionUser session, PrincipalAccessor principal, AccessGrantCache grants)
{
    public Guid? UserId => session.Id;

    public string UserName => session.FullName ?? "Usuario";

    /// <summary>La cuenta con que AuraStay da soporte. No factura ni firma a nombre de un negocio.</summary>
    private bool IsVendor => principal.Current?.IsInRole(nameof(UserRole.SuperAdmin)) == true;

    public Guid Property() => tenant.PropertyId ?? throw Refused("ErrNoProperty");

    public async Task<bool> AllowsAsync(string module) =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(module, AccessLevel.Edit);

    /// <summary>La propiedad, si quien está en sesión puede preparar facturas.</summary>
    public async Task<Guid> EditorAsync()
    {
        var propertyId = Property();
        return !IsVendor && await AllowsAsync(ModuleAccess.Payments) ? propertyId : throw Refused("ErrDenied");
    }

    /// <summary>La propiedad, si quien está en sesión puede cambiar sus datos de facturación.</summary>
    public async Task<Guid> BillingEditorAsync()
    {
        var propertyId = Property();
        return await AllowsAsync(ModuleAccess.Properties) ? propertyId : throw Refused("ErrBillingDenied");
    }

    /// <summary>Si puede cargar o quitar el sello: el administrador del negocio o a quien él se lo permita, como su contador.</summary>
    public async Task<bool> CanSealAsync() => !IsVendor && await AllowsAsync(ModuleAccess.Seal);

    /// <summary>La propiedad, si quien está en sesión puede cargar o quitar el sello.</summary>
    public async Task<Guid> SealEditorAsync()
    {
        var propertyId = Property();
        return await CanSealAsync() ? propertyId : throw Refused("ErrSealOwner");
    }

    public static InvalidOperationException Refused(string key, params object?[] values) =>
        new(values.Length == 0 ? InvoicingTexts.Get(key) : InvoicingTexts.Get(key, values));
}
