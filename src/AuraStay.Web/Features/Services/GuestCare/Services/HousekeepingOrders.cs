using System.Globalization;
using System.Text;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// La parte de un pedido del huésped que atiende Housekeeping, y el aviso que le llega.
/// </summary>
public static class HousekeepingOrders
{
    public const string Event = "ops.housekeeping_requested";

    private static readonly string[] Areas = ["limpieza", "housekeeping", "ama de llaves", "camaristas"];

    /// <summary>Si el área responsable de un servicio, escrita a mano en el catálogo, es la de Housekeeping.</summary>
    public static bool Handles(string area) => Areas.Contains(Plain(area));

    /// <summary>
    /// El aviso con lo que toca llevar o hacer, o <c>null</c> si nada del pedido es de Housekeeping o ya tiene responsable.
    /// </summary>
    public static StaffAlert? AlertFor(CareOrderRow order, string unit)
    {
        var lines = order.Lines.Where(l => Handles(l.Area) && l.AssignedToUserId is null).ToArray();
        if (lines.Length == 0) return null;

        var items = CareAssignment.Items(lines);

        return new StaffAlert(Event, Fit($"Pedido · {unit}", 200), Fit($"{items}.{CareAssignment.When(order)}", 2000), order.Code, order.Id,
            new { orderCode = order.Code, unit, items });
    }

    private static string Fit(string text, int max) => text.Length <= max ? text : text[..max];

    private static string Plain(string text)
    {
        var letters = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return string.Concat(letters);
    }
}
