using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

public enum TaxField { PostalCode, Vat, LodgingTax, Law, Meals }

/// <summary>Los impuestos de un negocio: lo que elige dentro de lo que admite la ley de su país.</summary>
public sealed record TaxProfile(string Country, string PostalCode, decimal Vat)
{
    public const int MaxLaw = 200;
    public const decimal MaxMeals = 99_999m;

    /// <summary>Las tasas que marca la ley. <c>null</c> en un país sin reglas: ahí el IVA se escribe.</summary>
    public ITaxRateRules? Rules { get; init; }

    /// <summary>Cuántos caracteres tiene el código postal de ese país; 0 si no se pide.</summary>
    public int PostalCodeLength { get; init; }

    public BusinessSales Sells { get; init; }
    public bool BorderNotice { get; init; }
    public LodgingTaxMode LodgingTaxMode { get; init; }
    public decimal LodgingTaxPercent { get; init; }
    public string LodgingTaxLaw { get; init; } = "";

    /// <summary>Los alimentos que ya van en la noche, por persona y sin IVA. <c>null</c> si no los incluye.</summary>
    public decimal? MealsPerGuestNight { get; init; }

    public SalesPlatforms Platforms { get; init; } = SalesPlatforms.None;

    /// <summary>Anticipo en por ciento. Se cambia en Propiedad.</summary>
    public decimal DepositPercent { get; init; }

    public string Currency { get; init; } = "MXN";

    public bool HasLodging => Sells != BusinessSales.Restaurant;
    public bool HasRestaurant => Sells != BusinessSales.Lodging;
    public bool ChargesLodgingTax => HasLodging && LodgingTaxMode != LodgingTaxMode.None;
    public string? State => Rules?.StateOf(PostalCode);

    /// <summary>Lo que impide guardar, cada problema en su campo.</summary>
    public IReadOnlyList<(TaxField Field, string Message)> ProblemsOn(DateOnly today)
    {
        List<(TaxField, string)> problems = [];
        if (Rules is not null)
        {
            if (PostalCode.Length != PostalCodeLength || !PostalCode.All(char.IsAsciiDigit))
                problems.Add((TaxField.PostalCode, InvoicingTexts.Get("PostalCodeInvalid")));
            if (Rules.VatFor(PostalCode, today).FirstOrDefault(r => r.Percent == Vat) is not { Allowed: true } rate)
                problems.Add((TaxField.Vat, InvoicingTexts.Get("VatNotAllowed")));
            else if (rate.NeedsNotice && !BorderNotice)
                problems.Add((TaxField.Vat, InvoicingTexts.Get("VatNoticeMissing")));
        }
        else if (!IsPercent(Vat))
            problems.Add((TaxField.Vat, InvoicingTexts.Get("RatesInvalid")));

        if (ChargesLodgingTax)
        {
            if (LodgingTaxPercent <= 0m || !IsPercent(LodgingTaxPercent))
                problems.Add((TaxField.LodgingTax, InvoicingTexts.Get("LodgingTaxMissing")));
            if (Rules is not null && string.IsNullOrWhiteSpace(LodgingTaxLaw) || LodgingTaxLaw.Length > MaxLaw)
                problems.Add((TaxField.Law, InvoicingTexts.Get("LodgingLawMissing")));
        }

        if (HasLodging && MealsPerGuestNight is { } meals && (meals is <= 0m or > MaxMeals || decimal.Round(meals, 2) != meals))
            problems.Add((TaxField.Meals, InvoicingTexts.Get("MealsInvalid")));

        return problems;
    }

    private static bool IsPercent(decimal value) => value is >= 0m and <= 100m && decimal.Round(value, 2) == value;
}
