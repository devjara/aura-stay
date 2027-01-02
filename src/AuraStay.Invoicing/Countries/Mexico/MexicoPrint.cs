using System.Globalization;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>La representación impresa del CFDI.</summary>
internal sealed class MexicoPrint : IInvoicePrintRules
{
    private const string ServiceUnit = "E48";
    private const string ActivityUnit = "ACT";
    private const string GenericKey = "01010101";
    private const string CreditNoteKey = "84111506";

    /// <summary>La clase «Hoteles y moteles y pensiones», para los extras y servicios que no tienen clave propia.</summary>
    private const string HotelKey = "90111500";

    private static readonly string[] Small =
    [
        "", "un", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez", "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve",
        "veinte", "veintiún", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis", "veintisiete", "veintiocho", "veintinueve"
    ];

    private static readonly string[] Tens = ["", "", "", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa"];

    private static readonly string[] Hundreds = ["", "ciento", "doscientos", "trescientos", "cuatrocientos", "quinientos", "seiscientos", "setecientos", "ochocientos", "novecientos"];

    public InvoiceLineCodes CodesOf(ChargeKind charge, InvoiceFileKind kind) => kind switch
    {
        InvoiceFileKind.Global => new(GenericKey, ActivityUnit),
        InvoiceFileKind.CreditNote => new(CreditNoteKey, ActivityUnit),
        _ => new(charge switch { ChargeKind.Lodging => "90111501", ChargeKind.Restaurant => "90101501", ChargeKind.Event => "80141902", _ => HotelKey }, ServiceUnit)
    };

    public string TypeOf(InvoiceFileKind kind) => InvoicingTexts.Get(kind == InvoiceFileKind.CreditNote ? "UiVoucherOut_MX" : "UiVoucherIn_MX");

    public string InWords(decimal amount, string currency)
    {
        var total = Math.Round(Math.Abs(amount), 2, MidpointRounding.AwayFromZero);
        var whole = (long)decimal.Truncate(total);
        var cents = (int)((total - whole) * 100m);
        var isPeso = currency == "MXN";
        var coin = !isPeso ? "" : whole == 1 ? " peso" : whole >= 1_000_000 && whole % 1_000_000 == 0 ? " de pesos" : " pesos";
        var words = whole == 0 ? "cero" : Spell(whole);
        return string.Create(CultureInfo.InvariantCulture, $"{char.ToUpperInvariant(words[0])}{words[1..]}{coin} {cents:00}/100 {(isPeso ? "M.N." : currency)}");
    }

    private static string Spell(long number) => number switch
    {
        < 30 => Small[number],
        < 100 => number % 10 == 0 ? Tens[number / 10] : $"{Tens[number / 10]} y {Small[number % 10]}",
        100 => "cien",
        < 1_000 => Join(Hundreds[number / 100], number % 100),
        < 2_000 => Join("mil", number % 1_000),
        < 1_000_000 => Join($"{Spell(number / 1_000)} mil", number % 1_000),
        < 2_000_000 => Join("un millón", number % 1_000_000),
        _ => Join($"{Spell(number / 1_000_000)} millones", number % 1_000_000)
    };

    private static string Join(string first, long rest) => rest == 0 ? first : $"{first} {Spell(rest)}";
}
