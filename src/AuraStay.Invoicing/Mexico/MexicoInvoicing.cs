using System.Text.RegularExpressions;

namespace AuraStay.Invoicing.Mexico;

/// <summary>México: un solo CFDI 4.0 con el hospedaje y el restaurante.</summary>
public sealed partial class MexicoInvoicing : ICountryInvoicing
{
    private const string PublicName = "PUBLICO EN GENERAL";

    public string Country => "MX";
    public string Currency => "MXN";
    public string TaxIdName => "RFC";
    public int PostalCodeLength => 5;
    public bool HasSeal => true;
    public bool HasGlobalInvoice => true;
    public bool HasAddenda => true;

    public TaxIdCheck CheckTaxId(string? taxId) => Rfc.Check(taxId);

    public bool IsGeneric(string? taxId) => Rfc.IsGeneric(taxId);

    public PartyKind? KindOf(string? taxId) => Rfc.Clean(taxId).Length is 12 or 13 ? Rfc.KindOf(taxId) : null;

    public IReadOnlyList<InvoiceOption> RegimesFor(PartyKind? kind) =>
        [.. SatCatalog.Regimes.Where(r => kind is not { } known || SatCatalog.Accepts(r.Code, known)).Select(r => new InvoiceOption(r.Code, r.Name))];

    public IReadOnlyList<InvoiceOption> UsesFor(string? regime) =>
        [.. SatCatalog.UsesFor(regime).Select(u => new InvoiceOption(u, InvoicingTexts.Get("Use" + u)))];

    public IReadOnlyList<InvoiceProblem> CheckIssuer(InvoiceIssuer issuer)
    {
        var problems = new List<InvoiceProblem>();
        var kind = Rfc.KindOf(issuer.TaxId);
        var name = CleanName(issuer.Name);

        if (Rfc.Check(issuer.TaxId) == TaxIdCheck.Invalid || Rfc.IsGeneric(issuer.TaxId))
            problems.Add(new(InvoiceField.TaxId, "IssuerRfcInvalid"));

        if (name.Length == 0)
            problems.Add(new(InvoiceField.Name, "IssuerNameMissing"));
        else if (kind == PartyKind.Company && CompanySuffix().IsMatch(name))
            problems.Add(new(InvoiceField.Name, "NameHasSuffix"));

        if (!SatCatalog.Accepts(issuer.Regime, kind))
            problems.Add(new(InvoiceField.Regime, "IssuerRegimeInvalid"));

        if (!PostalCode().IsMatch(issuer.PostalCode))
            problems.Add(new(InvoiceField.PostalCode, "PostalCodeInvalid"));

        if (issuer.Rates.Vat is < 0m or > 100m || issuer.Rates.LodgingTax is < 0m or > 100m)
            problems.Add(new(InvoiceField.Rates, "RatesInvalid"));

        return problems;
    }

    public InvoicePlan Plan(InvoiceRequest request)
    {
        var problems = new List<InvoiceProblem>();
        var warnings = new List<InvoiceProblem>();

        problems.AddRange(CheckIssuer(request.Issuer));
        CheckCharges(request.Charges, problems);
        var recipient = Recipient(request, problems, warnings);

        if (problems.Count > 0 || recipient is null)
            return new InvoicePlan([], problems) { Warnings = warnings };

        var lines = request.Charges.Select(c => c.Settled ?? Split(c, c.Rates ?? request.Issuer.Rates)).ToList();
        return new InvoicePlan([new InvoiceDocument("CFDI 4.0", recipient, lines)], []) { Warnings = warnings };
    }

    public InvoiceDocument CreditNote(InvoiceDocument original, decimal amount, string description)
    {
        var part = amount / original.Total;
        var net = Round(original.Net * part);
        var lodgingTax = Round(original.LodgingTax * part);
        var vat = original.Vat == 0m ? 0m : amount - net - lodgingTax;
        var use = original.Recipient.Use == SatCatalog.NoTaxEffect ? SatCatalog.NoTaxEffect : SatCatalog.Returns;

        return new InvoiceDocument(original.Name, original.Recipient with { Use = use },
            [new InvoiceLine(ChargeKind.Other, description, amount - vat - lodgingTax, vat, lodgingTax)]);
    }

    public string CancelCode(CancelReason reason) => reason switch
    {
        CancelReason.Replaced => "01",
        CancelReason.Duplicate => "02",
        CancelReason.NotDone => "03",
        _ => "04"
    };

    public SealCheck CheckSeal(byte[] certificate, byte[] privateKey, string password, string taxId, DateTime nowUtc) =>
        SealReader.Check(certificate, privateKey, password, taxId, nowUtc);

    /// <summary>Separa lo pagado en base e impuestos sin mover un centavo del total.</summary>
    public static InvoiceLine Split(InvoiceCharge charge, InvoiceRates rates)
    {
        var lodging = charge.Kind == ChargeKind.Lodging ? rates.LodgingTax : 0m;
        var net = Round(charge.Paid / (1m + (rates.Vat + lodging) / 100m));
        var lodgingTax = Round(net * lodging / 100m);
        return new InvoiceLine(charge.Kind, charge.Description, net, charge.Paid - net - lodgingTax, lodgingTax);
    }

    private static void CheckCharges(IReadOnlyList<InvoiceCharge> charges, List<InvoiceProblem> problems)
    {
        if (charges.Count == 0 || charges.Any(c => c.Paid <= 0m || Round(c.Paid) != c.Paid || string.IsNullOrWhiteSpace(c.Description)))
            problems.Add(new(InvoiceField.Charges, "ChargesInvalid"));
    }

    private InvoiceRecipient? Recipient(InvoiceRequest request, List<InvoiceProblem> problems, List<InvoiceProblem> warnings)
    {
        var customer = request.Customer;
        var place = request.Issuer.PostalCode;

        if (string.IsNullOrWhiteSpace(customer.Residence))
        {
            problems.Add(new(InvoiceField.Residence, "ResidenceMissing"));
            return null;
        }

        if (!string.Equals(customer.Residence, Country, StringComparison.OrdinalIgnoreCase))
            return Abroad(customer, place, problems);

        if (string.IsNullOrWhiteSpace(customer.TaxId) && customer.Kind == PartyKind.Person)
            return new InvoiceRecipient(Rfc.Public, PublicName, SatCatalog.NoObligations, SatCatalog.NoTaxEffect, place);

        return Local(customer, problems, warnings);
    }

    private static InvoiceRecipient? Abroad(InvoiceCustomer customer, string place, List<InvoiceProblem> problems)
    {
        if (string.IsNullOrWhiteSpace(customer.Name))
            problems.Add(new(InvoiceField.Name, "NameMissing"));

        if (string.IsNullOrWhiteSpace(customer.TaxId))
            problems.Add(new(InvoiceField.TaxId, "ForeignIdMissing"));

        if (string.IsNullOrWhiteSpace(customer.Name) || string.IsNullOrWhiteSpace(customer.TaxId))
            return null;

        return new InvoiceRecipient(Rfc.Foreign, CleanName(customer.Name), SatCatalog.NoObligations, SatCatalog.NoTaxEffect, place)
        {
            ForeignCountry = customer.Residence.Trim().ToUpperInvariant(),
            ForeignTaxId = customer.TaxId!.Trim()
        };
    }

    private static InvoiceRecipient? Local(InvoiceCustomer customer, List<InvoiceProblem> problems, List<InvoiceProblem> warnings)
    {
        var before = problems.Count;
        var rfc = Rfc.Clean(customer.TaxId);
        var check = Rfc.Check(rfc);
        var name = CleanName(customer.Name);
        var kind = Rfc.KindOf(rfc);
        var uses = SatCatalog.UsesFor(customer.Regime);

        if (rfc.Length == 0)
            problems.Add(new(InvoiceField.TaxId, "RfcMissing"));
        else if (check == TaxIdCheck.Invalid || Rfc.IsGeneric(rfc))
            problems.Add(new(InvoiceField.TaxId, "RfcInvalid"));
        else if (kind != customer.Kind)
            problems.Add(new(InvoiceField.TaxId, kind == PartyKind.Company ? "RfcIsCompany" : "RfcIsPerson"));
        else if (check == TaxIdCheck.Doubtful)
            warnings.Add(new(InvoiceField.TaxId, "RfcDoubtful"));

        if (name.Length == 0)
            problems.Add(new(InvoiceField.Name, "NameMissing"));
        else if (customer.Kind == PartyKind.Company && CompanySuffix().IsMatch(name))
            problems.Add(new(InvoiceField.Name, "NameHasSuffix"));

        if (!SatCatalog.Accepts(customer.Regime, customer.Kind))
            problems.Add(new(InvoiceField.Regime, "RegimeInvalid"));
        else if (customer.Use is not null && !uses.Contains(customer.Use))
            problems.Add(new(InvoiceField.Use, "UseInvalid"));

        if (!PostalCode().IsMatch(customer.PostalCode ?? ""))
            problems.Add(new(InvoiceField.PostalCode, "PostalCodeInvalid"));

        return problems.Count > before
            ? null
            : new InvoiceRecipient(rfc, name, customer.Regime!, customer.Use ?? uses[0], customer.PostalCode!);
    }

    private static string CleanName(string? name) => Spaces().Replace(name ?? "", " ").Trim().ToUpperInvariant();

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    [GeneratedRegex(@"^[0-9]{5}$")]
    private static partial Regex PostalCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\s,]+(S\.?\s?A\.?(\s?P\.?\s?I\.?)?(\s?DE\s?C\.?\s?V\.?)?|S\.?\s?DE\s?R\.?\s?L\.?(\s?DE\s?C\.?\s?V\.?)?|S\.?\s?A\.?\s?S\.?|S\.?\s?C\.?|A\.?\s?C\.?)$")]
    private static partial Regex CompanySuffix();
}
