using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using Microsoft.AspNetCore.Components;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Pedir la factura dentro del portal.</summary>
public partial class GuestPortal
{
    [Inject] private PortalInvoiceService Invoices { get; set; } = default!;

    private StayInvoice? _invoice;
    private bool _invoiceOpen;

    private void OpenInvoice() => _invoiceOpen = true;

    /// <summary>Quien llama ya tiene el turno de <see cref="_dbGate"/>. Si falla, el portal sigue sin la tarjeta.</summary>
    private async Task LoadInvoiceAsync(PortalSession session)
    {
        try { _invoice = await Invoices.GetAsync(session, _lifetime.Token); }
        catch (Exception ex) when (ex is not OperationCanceledException) { Log.LogWarning(ex, "El portal no pudo leer los datos de factura."); }
    }

    private async Task SendInvoiceAsync(InvoiceCustomer? customer, string? email)
    {
        if (_session is not { } current) return;
        await _dbGate.WaitAsync(_lifetime.Token);
        try
        {
            await Invoices.SendAsync(current, customer, email, _lifetime.Token);
            await LoadInvoiceAsync(current);
        }
        finally { _dbGate.Release(); }
    }
}
