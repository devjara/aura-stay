namespace AuraStay.Invoicing.Models;

/// <summary>Dónde se arregla un rechazo.</summary>
public enum StampPlace
{
    /// <summary>Los datos del cliente.</summary>
    Customer,

    /// <summary>Los datos del negocio.</summary>
    Business,

    /// <summary>El sello con que firma el negocio.</summary>
    Seal,

    /// <summary>Un cargo, un pago o un impuesto de la cuenta.</summary>
    Charges,

    /// <summary>El periodo de la factura global.</summary>
    Period,

    /// <summary>La fecha con que se firmó.</summary>
    Date,

    /// <summary>La cuenta con el servicio de timbrado.</summary>
    Provider,

    /// <summary>El archivo que arma AuraStay. Nadie del negocio lo puede corregir.</summary>
    Ours
}

/// <summary>Un rechazo explicado: dónde se arregla y, si es un dato del cliente que se corrige ahí mismo, cuál.</summary>
public sealed record StampIssue(StampPlace Place, string Key, InvoiceField? Field = null)
{
    public string Title => InvoicingTexts.Get($"Issue{Key}");

    public string Help => InvoicingTexts.Get($"Issue{Key}Text");
}
