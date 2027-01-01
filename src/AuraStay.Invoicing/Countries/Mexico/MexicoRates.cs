using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El IVA general y el de la franja fronteriza.</summary>
internal sealed class MexicoRates : ITaxRateRules
{
    public const decimal General = 16m;
    public const decimal Border = 8m;

    private static readonly DateOnly BorderUntil = new(2027, 12, 31);

    private static readonly (int First, int Last, string Name)[] States =
    [
        (1, 16, "Ciudad de México"), (20, 20, "Aguascalientes"), (21, 22, "Baja California"), (23, 23, "Baja California Sur"), (24, 24, "Campeche"),
        (25, 27, "Coahuila"), (28, 28, "Colima"), (29, 30, "Chiapas"), (31, 33, "Chihuahua"), (34, 35, "Durango"), (36, 38, "Guanajuato"),
        (39, 41, "Guerrero"), (42, 43, "Hidalgo"), (44, 49, "Jalisco"), (50, 57, "Estado de México"), (58, 61, "Michoacán"), (62, 62, "Morelos"),
        (63, 63, "Nayarit"), (64, 67, "Nuevo León"), (68, 71, "Oaxaca"), (72, 75, "Puebla"), (76, 76, "Querétaro"), (77, 77, "Quintana Roo"),
        (78, 79, "San Luis Potosí"), (80, 82, "Sinaloa"), (83, 85, "Sonora"), (86, 86, "Tabasco"), (87, 89, "Tamaulipas"), (90, 90, "Tlaxcala"),
        (91, 96, "Veracruz"), (97, 97, "Yucatán"), (98, 99, "Zacatecas")
    ];

    /// <summary>Si con esa tasa se puede facturar desde ese código postal.</summary>
    public static bool Allows(decimal vat, string? postalCode) => vat == General || vat == Border && BorderZone.Has(postalCode);

    public IReadOnlyList<VatRate> VatFor(string? postalCode, DateOnly today)
    {
        var inZone = BorderZone.Has(postalCode);
        var help = !inZone ? "VatBorderOutside" : today > BorderUntil ? "VatBorderEnded" : "VatBorderHelp";
        return
        [
            new(General, InvoicingTexts.Get("VatGeneral"), InvoicingTexts.Get("VatGeneralHelp"), true, false),
            new(Border, InvoicingTexts.Get("VatBorder"), InvoicingTexts.Get(help), inZone && today <= BorderUntil, true)
        ];
    }

    public string? StateOf(string? postalCode) =>
        FiscalData.IsPostalCode(postalCode) && int.Parse(postalCode![..2]) is var prefix ? States.FirstOrDefault(s => s.First <= prefix && prefix <= s.Last).Name : null;
}
