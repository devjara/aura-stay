namespace AuraStay.Invoicing.Models;

/// <summary>La clave de lo que se vende y la de su unidad.</summary>
public sealed record InvoiceLineCodes(string Product, string Unit)
{
    public string UnitName => InvoicingTexts.Get("Unit" + Unit);
}
