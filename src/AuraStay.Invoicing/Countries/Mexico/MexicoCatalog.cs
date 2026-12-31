using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Los catálogos del SAT con sus nombres, para elegir en pantalla.</summary>
internal sealed class MexicoCatalog : ITaxCatalog
{
    public int PostalCodeLength => 5;

    public IReadOnlyList<InvoiceOption> RegimesFor(PartyKind? kind) =>
        [.. SatCatalog.Regimes.Where(r => kind is not { } known || SatCatalog.Accepts(r.Code, known)).Select(r => new InvoiceOption(r.Code, r.Name))];

    public IReadOnlyList<InvoiceOption> UsesFor(string? regime) =>
        [.. SatCatalog.UsesFor(regime).Select(u => new InvoiceOption(u, InvoicingTexts.Get("Use" + u)))];
}
