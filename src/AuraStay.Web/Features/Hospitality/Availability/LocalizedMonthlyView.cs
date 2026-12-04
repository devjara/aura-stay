using System.Globalization;
using Microsoft.AspNetCore.Components.Rendering;

namespace AuraStay.Web.Features.Hospitality.Availability;

/// <summary>
/// Conserva el render del paquete y limita el idioma español a esta vista,
/// sin modificar la cultura global ni la de otros circuitos.
/// </summary>
public sealed class LocalizedMonthlyView : BlazorCalendar.MonthlyView
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-MX");
            base.BuildRenderTree(builder);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }
}
