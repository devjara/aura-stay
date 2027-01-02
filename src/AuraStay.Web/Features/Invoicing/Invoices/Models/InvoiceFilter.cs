namespace AuraStay.Web.Features.Invoicing.Invoices.Models;

/// <summary>Qué renglones se ven en Facturas.</summary>
public enum InvoiceShow { All, Requested, Pending, Prepared, Stamped, Attention }

/// <summary>Lo elegido en la barra de filtros de Facturas.</summary>
public sealed record InvoiceFilter(DateOnly From, DateOnly To, InvoiceShow Show = InvoiceShow.All, string? Search = null)
{
    /// <summary>Lo que se ve al entrar: los últimos 30 días.</summary>
    public static InvoiceFilter Default(DateOnly today) => new(today.AddDays(1 - InvoiceBoard.DefaultDays), today);
}
