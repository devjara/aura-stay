namespace AuraStay.Invoicing.Models;

/// <summary>Un renglón del archivo de una factura, listo para enseñarse.</summary>
public sealed record InvoiceFileLine(int Depth, string Open, IReadOnlyList<InvoiceFileValue> Values, string Close)
{
    /// <summary>Si es de lo que pide la empresa y no de la factura.</summary>
    public bool IsExtra { get; init; }

    public override string ToString() => Open + string.Concat(Values.Select(v => $" {v.Name}={v.Quoted}")) + Close;
}

/// <summary>Un dato del renglón, con las comillas y los caracteres como van en el archivo.</summary>
public sealed record InvoiceFileValue(string Name, string Quoted)
{
    /// <summary>Todavía no se sabe: se pregunta en cada factura.</summary>
    public bool IsAsked { get; init; }
}
