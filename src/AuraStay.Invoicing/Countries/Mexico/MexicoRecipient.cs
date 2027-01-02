using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El receptor del CFDI, o lo que le falta para poder escribirse.</summary>
internal sealed record MexicoRecipient(InvoiceRecipient? Recipient, IReadOnlyList<InvoiceProblem> Problems, IReadOnlyList<InvoiceProblem> Warnings)
{
    /// <summary>El nombre de la factura global. En una suelta el SAT pediría los datos de la global.</summary>
    internal const string PublicName = "PUBLICO EN GENERAL";

    /// <summary>Quien no tiene régimen ni código postal propios lleva <paramref name="place"/>, el del negocio.</summary>
    public static MexicoRecipient For(InvoiceCustomer customer, string place)
    {
        if (string.IsNullOrWhiteSpace(customer.Residence))
            return Missing([new(InvoiceField.Residence, "ResidenceMissing")]);

        if (!string.Equals(customer.Residence, MexicoInvoicing.Iso, StringComparison.OrdinalIgnoreCase))
            return Abroad(customer, place);

        return string.IsNullOrWhiteSpace(customer.TaxId) && customer.Kind == PartyKind.Person
            ? WithoutRfc(customer, place)
            : Local(customer);
    }

    private static MexicoRecipient WithoutRfc(InvoiceCustomer customer, string place)
    {
        var name = customer.IsGeneralPublic ? PublicName : FiscalData.CleanName(customer.Name);

        return name.Length == 0 ? Missing([new(InvoiceField.Name, "NameMissing")])
            : !customer.IsGeneralPublic && name.Replace('Ú', 'U') == PublicName ? Missing([new(InvoiceField.Name, "NameIsPublic")])
            : Ready(new InvoiceRecipient(Rfc.Public.Value, name, SatCatalog.NoObligations, SatCatalog.NoTaxEffect, place));
    }

    private static MexicoRecipient Abroad(InvoiceCustomer customer, string place)
    {
        var problems = new List<InvoiceProblem>();

        if (SatCountries.CodeOf(customer.Residence) is null)
            problems.Add(new(InvoiceField.Residence, "ResidenceMissing"));

        if (string.IsNullOrWhiteSpace(customer.Name))
            problems.Add(new(InvoiceField.Name, "NameMissing"));

        if (string.IsNullOrWhiteSpace(customer.TaxId))
            problems.Add(new(InvoiceField.TaxId, "ForeignIdMissing"));

        return problems.Count > 0 ? Missing(problems)
            : Ready(new InvoiceRecipient(Rfc.Foreign.Value, FiscalData.CleanName(customer.Name), SatCatalog.NoObligations, SatCatalog.NoTaxEffect, place)
            {
                ForeignCountry = customer.Residence.Trim().ToUpperInvariant(),
                ForeignTaxId = customer.TaxId!.Trim()
            });
    }

    private static MexicoRecipient Local(InvoiceCustomer customer)
    {
        var problems = new List<InvoiceProblem>();
        var warnings = new List<InvoiceProblem>();
        var rfc = Rfc.Parse(customer.TaxId);
        var name = FiscalData.CleanName(customer.Name);
        var uses = SatCatalog.UsesFor(customer.Regime);

        if (Rfc.Clean(customer.TaxId).Length == 0)
            problems.Add(new(InvoiceField.TaxId, "RfcMissing"));
        else if (rfc is null)
            problems.Add(new(InvoiceField.TaxId, customer.Kind == PartyKind.Company ? "RfcInvalidCompany" : "RfcInvalidPerson"));
        else if (rfc.IsGeneric)
            problems.Add(new(InvoiceField.TaxId, "RfcGeneric"));
        else if (rfc.Kind != customer.Kind)
            problems.Add(new(InvoiceField.TaxId, rfc.Kind == PartyKind.Company ? "RfcIsCompany" : "RfcIsPerson"));
        else if (!rfc.HasMatchingDigit)
            warnings.Add(new(InvoiceField.TaxId, "RfcDoubtful"));

        if (name.Length == 0)
            problems.Add(new(InvoiceField.Name, "NameMissing"));
        else if (customer.Kind == PartyKind.Company && FiscalData.HasLegalType(name))
            problems.Add(new(InvoiceField.Name, "NameHasSuffix"));

        if (!SatCatalog.Accepts(customer.Regime, customer.Kind))
            problems.Add(new(InvoiceField.Regime, "RegimeInvalid"));
        else if (customer.Use is not null && !uses.Contains(customer.Use))
            problems.Add(new(InvoiceField.Use, "UseInvalid"));

        if (!FiscalData.IsPostalCode(customer.PostalCode))
            problems.Add(new(InvoiceField.PostalCode, "PostalCodeInvalid"));

        return problems.Count > 0 || rfc is null
            ? new(null, problems, warnings)
            : new(new InvoiceRecipient(rfc.Value, name, customer.Regime!, customer.Use ?? uses[0], customer.PostalCode!), [], warnings);
    }

    private static MexicoRecipient Ready(InvoiceRecipient recipient) => new(recipient, [], []);

    private static MexicoRecipient Missing(IReadOnlyList<InvoiceProblem> problems) => new(null, problems, []);
}
