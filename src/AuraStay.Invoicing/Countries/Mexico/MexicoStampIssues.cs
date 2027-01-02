using System.Text.RegularExpressions;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Los rechazos que puede tener una factura de hospedaje, restaurante o eventos, según la matriz de errores del SAT y la lista de SW.</summary>
internal static partial class MexicoStampIssues
{
    private static readonly StampIssue Name = new(StampPlace.Customer, "Name", InvoiceField.Name);
    private static readonly StampIssue PostalCode = new(StampPlace.Customer, "PostalCode", InvoiceField.PostalCode);
    private static readonly StampIssue Regime = new(StampPlace.Customer, "Regime", InvoiceField.Regime);
    private static readonly StampIssue Use = new(StampPlace.Customer, "Use", InvoiceField.Use);
    private static readonly StampIssue TaxId = new(StampPlace.Customer, "TaxId", InvoiceField.TaxId);

    /// <summary>Todos los códigos que se explican.</summary>
    private static readonly IReadOnlyDictionary<string, StampIssue> ByCode = Build(
        (TaxId, ["CFDI40143"]),
        (Name, ["CFDI40144", "CFDI40145", "CFDI40146"]),
        (PostalCode, ["CFDI40147", "CFDI40148"]),
        (Regime, ["CFDI40157", "CFDI40158"]),
        (Use, ["CFDI40160", "CFDI40161"]),
        (new(StampPlace.Customer, "Abroad", InvoiceField.Residence), ["CFDI40150", "CFDI40151", "CFDI40152", "CFDI40153", "CFDI40154", "CFDI40156"]),

        (new(StampPlace.Business, "BusinessName"), ["CFDI40138", "CFDI40139"]),
        (new(StampPlace.Business, "BusinessRegime"), ["CFDI40140", "CFDI40141"]),
        (new(StampPlace.Business, "BusinessPostalCode"), ["CFDI40126"]),
        (new(StampPlace.Business, "BusinessBlocked"), ["402"]),

        (new(StampPlace.Seal, "SealRevoked"), ["304"]),
        (new(StampPlace.Seal, "SealExpired"), ["305"]),
        (new(StampPlace.Seal, "SealInvalid"), ["303", "306", "308", "CFDI40106"]),

        (new(StampPlace.Charges, "ChargeZero"), ["CFDI40166", "CFDI40174"]),
        (new(StampPlace.Charges, "ChargeTax"), ["CFDI40164", "CFDI40179", "CFDI40219"]),
        (new(StampPlace.Charges, "ChargePayment"), ["CFDI40104"]),
        (new(StampPlace.Charges, "ChargeLimit"), ["CFDI40120"]),

        (new(StampPlace.Period, "Period"), ["CFDI40131", "CFDI40133", "CFDI40134", "CFDI40135", "CFDI40136"]),
        (new(StampPlace.Date, "Date"), ["401", "CFDI40101"]),

        (new(StampPlace.Provider, "NoStamps"), ["AU2001", "S2000"]),
        (new(StampPlace.Provider, "Access"), ["AU2000", "AU2002", "AU4000", "AU4101", "S2101", "S2102"]),

        (new(StampPlace.Ours, "Ours"),
        [
            "301", "307", "CFDI3307", "CFDI40102", "CFDI40103", "CFDI40105",
            .. Codes(40107, 40119), "CFDI40121", "CFDI40123", "CFDI40124", "CFDI40125", .. Codes(40127, 40130), "CFDI40132", "CFDI40137",
            "CFDI40149", "CFDI40155", "CFDI40159", "CFDI40162", "CFDI40163", "CFDI40165", .. Codes(40167, 40173), .. Codes(40175, 40178), "CFDI40180",
            "CFDI40201", "CFDI40204", "CFDI40205", .. Codes(40212, 40218), "CFDI40220", "CFDI40221", .. Codes(140226, 140228)
        ]));

    /// <summary>El código manda. Sin uno conocido, se busca el dato del cliente que nombra el mensaje.</summary>
    public static StampIssue? Find(string reason, string? detail)
    {
        var code = Leading().Match(reason) is { Success: true } first ? first.Value.Trim() : Inside().Match($"{reason} {detail}").Value;
        return ByCode.TryGetValue(code.ToUpperInvariant(), out var known) ? known : code.Length > 0 && Official().IsMatch(code) ? null : Named($"{reason} {detail}");
    }

    private static StampIssue? Named(string text)
    {
        bool Says(string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
        return Says("DomicilioFiscalReceptor") ? PostalCode
            : Says("RegimenFiscalReceptor") || Says("RegimenFiscalR") ? Regime
            : Says("UsoCFDI") ? Use
            : !Says("receptor") ? null
            : Says("Nombre") ? Name
            : Says("Rfc") ? TaxId : null;
    }

    private static IEnumerable<string> Codes(int from, int to) => Enumerable.Range(from, to - from + 1).Select(n => $"CFDI{n}");

    private static Dictionary<string, StampIssue> Build(params (StampIssue Issue, string[] Codes)[] groups) =>
        groups.SelectMany(g => g.Codes.Select(c => (c, g.Issue))).ToDictionary(p => p.c, p => p.Issue);

    [GeneratedRegex(@"^\s*(?:[A-Z]{1,8}\d{2,6}|\d{3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex Leading();

    [GeneratedRegex(@"\bCFDI\d{4,6}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Inside();

    /// <summary>Los de la matriz del SAT: si no se explican, se enseña lo que dice el SAT.</summary>
    [GeneratedRegex(@"^CFDI1?40\d{3}$", RegexOptions.IgnoreCase)]
    private static partial Regex Official();
}
