using System.Globalization;
using AuraStay.Invoicing;

namespace AuraStay.Web.Features.Invoicing.Requests.Models;

/// <summary>De qué cuenta es la factura, dicho para el cliente.</summary>
public static class DataDates
{
    /// <summary>«Cabaña Dunas, del 11 al 14 de febrero». Sin llegada, solo el día.</summary>
    public static string Describe(string place, DateOnly? from, DateOnly to)
    {
        var culture = CultureInfo.CurrentUICulture;
        var format = InvoicingTexts.Get("UiDayMonth");
        var end = to.ToString(format, culture);
        if (from is not { } start || start == to)
            return InvoicingTexts.Get("UiDataOneDay", place, end);
        return InvoicingTexts.Get("UiDataDays", place, start.Month == to.Month && start.Year == to.Year ? start.Day.ToString(culture) : start.ToString(format, culture), end);
    }
}
