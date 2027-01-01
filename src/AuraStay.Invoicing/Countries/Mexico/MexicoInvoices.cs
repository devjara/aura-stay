using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El CFDI 4.0: revisa los datos y reúne al receptor con sus renglones.</summary>
internal sealed class MexicoInvoices : IInvoiceRules
{
    public bool HasAddenda => true;

    public IReadOnlyList<InvoiceProblem> CheckIssuer(InvoiceIssuer issuer)
    {
        var problems = new List<InvoiceProblem>();
        var rfc = Rfc.Parse(issuer.TaxId);
        var kind = Rfc.Clean(issuer.TaxId).Length == Rfc.CompanyLength ? PartyKind.Company : PartyKind.Person;
        var name = FiscalData.CleanName(issuer.Name);

        if (rfc is null or { IsGeneric: true })
            problems.Add(new(InvoiceField.TaxId, "IssuerRfcInvalid"));

        if (name.Length == 0)
            problems.Add(new(InvoiceField.Name, "IssuerNameMissing"));
        else if (kind == PartyKind.Company && FiscalData.HasLegalType(name))
            problems.Add(new(InvoiceField.Name, "NameHasSuffix"));

        if (!SatCatalog.Accepts(issuer.Regime, kind))
            problems.Add(new(InvoiceField.Regime, "IssuerRegimeInvalid"));

        if (!FiscalData.IsPostalCode(issuer.PostalCode))
            problems.Add(new(InvoiceField.PostalCode, "PostalCodeInvalid"));

        if (issuer.Rates.Vat is < 0m or > 100m || issuer.Rates.LodgingTax is < 0m or > 100m)
            problems.Add(new(InvoiceField.Rates, "RatesInvalid"));
        else if (!MexicoRates.Allows(issuer.Rates.Vat, issuer.PostalCode))
            problems.Add(new(InvoiceField.Rates, "VatNotAllowed"));

        return problems;
    }

    public InvoicePlan Plan(InvoiceRequest request)
    {
        var problems = new List<InvoiceProblem>(CheckIssuer(request.Issuer));
        if (!MexicoTaxes.CanSplit(request.Charges))
            problems.Add(new(InvoiceField.Charges, "ChargesInvalid"));

        var (recipient, missing, warnings) = MexicoRecipient.For(request.Customer, request.Issuer.PostalCode);
        problems.AddRange(missing);

        var payment = MexicoPayments.For(request.Settlement);
        if (payment.Problem is { } unknown)
            problems.Add(unknown);

        if (problems.Count > 0 || recipient is null)
            return new InvoicePlan([], problems) { Warnings = warnings };

        var lines = request.Charges.Select(c => c.Settled ?? MexicoTaxes.Split(c, c.Rates ?? request.Issuer.Rates)).ToList();
        return new InvoicePlan([new InvoiceDocument("CFDI 4.0", recipient, lines) { Payment = payment.Terms }], []) { Warnings = warnings };
    }

    public InvoiceDocument CreditNote(InvoiceDocument original, decimal amount, string description)
    {
        var use = original.Recipient.Use == SatCatalog.NoTaxEffect ? SatCatalog.NoTaxEffect : SatCatalog.Returns;
        return new InvoiceDocument(original.Name, original.Recipient with { Use = use }, MexicoTaxes.Refund(original, amount, description)) { Payment = original.Payment };
    }

    public string CancelCode(CancelReason reason) => reason switch
    {
        CancelReason.Replaced => "01",
        CancelReason.Duplicate => "02",
        CancelReason.NotDone => "03",
        _ => "04"
    };
}
