using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Requests.Models;

/// <summary>Los datos fiscales que mandó un cliente.</summary>
public sealed record ReceivedData(InvoiceCustomer Customer, string Email, DateTime On, InvoiceDataOrigin Origin);

/// <summary>El enlace que se le mandó a un cliente y sigue sirviendo.</summary>
public sealed record DataLink(string Token, InvoiceLinkChannel Channel, DateTime SentAt, DateTime ExpiresAt);

/// <summary>Lo que un cliente mandó para su factura, o el enlace con que se le pidió.</summary>
public sealed record DataRequest(ReceivedData? Received, DataLink? Link);

/// <summary>Quien ya mandó sus datos y todavía no se puede facturar: sigue hospedado o le falta pagar.</summary>
public sealed record WaitingGuest(Guid BookingId, string Name, string Label, DateOnly CheckOut, decimal Total, decimal Balance, string Currency, bool IsStaying, ReceivedData Received);

/// <summary>El identificador fiscal que se enseña fuera del panel: solo el final.</summary>
public static class TaxIdMask
{
    public static string Tail(string? taxId) => taxId is { Length: > 3 } value ? value[^3..] : "";
}

/// <summary>Lo que hace falta para pintar el formulario de un cliente.</summary>
public sealed record CustomerForm(ICountryInvoicing Rules, InvoiceIssuer Issuer, string Country, string Name = "", string Email = "");

/// <summary>Los datos ya mandados, sin el identificador completo.</summary>
public sealed record SentData(string Name, string TaxIdTail, string Email);

/// <summary>Lo que ve quien abre el enlace. Sin <see cref="Form"/>, el enlace ya venció.</summary>
public sealed record LinkView(Guid PropertyId, string PropertyName, string? WhatsApp, CustomerForm? Form)
{
    public string Place { get; init; } = "";
    public DateOnly? StartsOn { get; init; }
    public DateOnly EndsOn { get; init; }
    public decimal Total { get; init; }
    public string Currency { get; init; } = "";

    /// <summary>Si ya mandó sus datos. No se dice cuáles: el enlace pudo pasar por otras manos.</summary>
    public bool IsSent { get; init; }
}

/// <summary>La factura de una estancia en curso, para el portal del huésped.</summary>
public sealed record StayInvoice(CustomerForm Form)
{
    public SentData? Sent { get; init; }

    /// <summary>Con qué datos se le facturó la última vez.</summary>
    public SentData? Past { get; init; }
}
