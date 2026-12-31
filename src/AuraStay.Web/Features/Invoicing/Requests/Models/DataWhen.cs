using System.Globalization;
using AuraStay.Invoicing;

namespace AuraStay.Web.Features.Invoicing.Requests.Models;

/// <summary>Los días y las horas de una solicitud, dichos para recepción.</summary>
public static class DataWhen
{
    /// <summary>«hoy a las 10:42», «ayer a las 18:05» o «el 4 feb a las 9:00».</summary>
    public static string Describe(DateTime at)
    {
        var time = at.ToString("HH:mm", CultureInfo.InvariantCulture);
        return (DateTime.Today - at.Date).Days switch
        {
            0 => InvoicingTexts.Get("UiWhenToday", time),
            1 => InvoicingTexts.Get("UiWhenYesterday", time),
            _ => InvoicingTexts.Get("UiWhenDay", at.ToString("d MMM", CultureInfo.CurrentUICulture), time)
        };
    }

    /// <summary>«31 de enero».</summary>
    public static string Day(DateOnly day) => day.ToString(InvoicingTexts.Get("UiDayMonth"), CultureInfo.CurrentUICulture);
}
