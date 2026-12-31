using System.Globalization;
using System.Resources;
using AuraStay.Invoicing.Contracts;

namespace AuraStay.Invoicing;

/// <summary>Los textos de facturación, en el idioma de quien mira la pantalla.</summary>
public static class InvoicingTexts
{
    public static readonly ResourceManager Resources =
        new("AuraStay.Invoicing.Resources.InvoicingTexts", typeof(InvoicingTexts).Assembly);

    public static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture)
        ?? throw new InvalidOperationException($"Falta el texto «{key}» de facturación.");

    public static string Get(string key, params object?[] values) => string.Format(CultureInfo.CurrentUICulture, Get(key), values);

    /// <summary>El texto propio de un país, guardado como <c>Clave_MX</c>.</summary>
    public static string Text(this ICountryInvoicing rules, string key) => Get($"{key}_{rules.Country}");
}
