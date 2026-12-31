using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using AuraStay.Web.Features.Invoicing.Requests.Services;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Los datos fiscales que el huésped deja desde el portal. Antes de todo comprueba que su sesión siga abierta.</summary>
public sealed class PortalInvoiceService(GuestPortalService portal, CustomerDataService data)
{
    /// <summary>Su factura, o <c>null</c> si el negocio todavía no factura.</summary>
    public async Task<StayInvoice?> GetAsync(PortalSession session, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        return await data.OfStayAsync(session.PropertyId, stay.Id, ct);
    }

    /// <summary>Guarda sus datos. Sin <paramref name="customer"/>, los de su última factura.</summary>
    public async Task SendAsync(PortalSession session, InvoiceCustomer? customer, string? email, CancellationToken ct = default)
    {
        var stay = await portal.GetStayAsync(session, ct);
        await data.SendForStayAsync(session.PropertyId, stay.Id, customer, email, ct);
    }
}
