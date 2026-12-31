using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Un régimen fiscal del SAT y quién puede tenerlo.</summary>
public sealed record SatRegime(string Code, bool ForPerson, bool ForCompany)
{
    public string Name => InvoicingTexts.Get("Regime" + Code);
}

/// <summary>Los catálogos del SAT que usa un hotel.</summary>
public static class SatCatalog
{
    public const string NoObligations = "616";
    public const string GeneralExpenses = "G03";
    public const string NoTaxEffect = "S01";

    /// <summary>Devoluciones, descuentos o bonificaciones: el de las notas de crédito.</summary>
    public const string Returns = "G02";

    /// <summary>La forma de pago de lo que todavía no se paga.</summary>
    public const string ToBeDefined = "99";

    /// <summary>Pago en una sola exhibición.</summary>
    public const string OnePayment = "PUE";

    /// <summary>Pago en parcialidades o diferido.</summary>
    public const string Installments = "PPD";

    public static readonly IReadOnlyList<SatRegime> Regimes =
    [
        new("601", false, true), new("603", false, true), new("605", true, false), new("606", true, false),
        new("607", true, false), new("608", true, false), new("610", true, true), new("611", true, false),
        new("612", true, false), new("614", true, false), new("615", true, false), new("616", true, false),
        new("620", false, true), new("621", true, false), new("622", false, true), new("623", false, true),
        new("624", false, true), new("625", true, false), new("626", true, true)
    ];

    private static readonly HashSet<string> CanDeduct =
        ["601", "603", "606", "612", "620", "621", "622", "623", "624", "625", "626"];

    public static bool Accepts(string? regime, PartyKind kind) =>
        Regimes.Any(r => r.Code == regime && (kind == PartyKind.Company ? r.ForCompany : r.ForPerson));

    /// <summary>Los usos que admite un régimen, con el más común primero.</summary>
    public static IReadOnlyList<string> UsesFor(string? regime) =>
        regime is not null && CanDeduct.Contains(regime) ? [GeneralExpenses, NoTaxEffect] : [NoTaxEffect];
}
