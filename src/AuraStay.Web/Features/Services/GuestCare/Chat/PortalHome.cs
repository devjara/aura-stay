using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Las tres vistas del portal, en el orden de su barra.</summary>
public enum PortalTab { Home, Order, Chat }

/// <summary>Un restaurante de la propiedad y su horario de hoy, para el Inicio del portal.</summary>
public sealed record PortalVenue(Guid Id, string Name, string Hours, bool TakesTables = false);

/// <summary>La estancia como la lee el huésped: cuándo sale y en qué noche va.</summary>
public sealed record PortalStay(string Title, string CheckoutTime, int Night, int Nights)
{
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    /// <summary>«Noche 3 de 4», o las noches que fueron si ya es el día de salida.</summary>
    public string? Caption { get; private init; }

    public static PortalStay Of(InHouseStay stay, DateOnly today)
    {
        var nights = stay.Departure.DayNumber - stay.Arrival.DayNumber;
        var night = Math.Clamp(today.DayNumber - stay.Arrival.DayNumber + 1, 0, nights);
        var title = (stay.Departure.DayNumber - today.DayNumber) switch
        {
            <= 0 => "Sales hoy",
            1 => "Sales mañana",
            _ => $"Sales el {stay.Departure.ToString("dddd d 'de' MMMM", Spanish)}"
        };

        return new(title, stay.CheckoutAt.ToLocalTime().ToString("HH:mm", Spanish), night, nights)
        {
            Caption = nights == 0 ? null
                : today >= stay.Departure ? nights == 1 ? "1 noche" : $"{nights} noches"
                : $"Noche {night} de {nights}"
        };
    }
}

/// <summary>Los pedidos que el huésped ve en Inicio y cómo se cuentan.</summary>
public static class PortalOrders
{
    public static readonly IReadOnlyList<string> Steps = ["Recibido", "En proceso", "Entregado"];

    /// <summary>Los que siguen en curso y el último que terminó hoy.</summary>
    public static IReadOnlyList<CareOrderRow> ForHome(IReadOnlyList<CareOrderRow> orders, DateOnly today)
    {
        var own = orders.Where(o => o.Channel == CareChannel.Portal).OrderByDescending(o => o.CreatedAt).ToList();
        var finished = own
            .Where(o => o.State is CareState.Delivered or CareState.Cancelled && LocalDay(o.DeliveredAt ?? o.CreatedAt) == today)
            .OrderByDescending(o => o.DeliveredAt ?? o.CreatedAt)
            .Take(1);
        return [.. own.Where(o => o.Active), .. finished];
    }

    /// <summary>El paso en que va, o <c>null</c> si no llegará a entregarse.</summary>
    public static int? Step(CareState state) => state switch
    {
        CareState.Received => 0,
        CareState.InProgress => 1,
        CareState.Delivered => 2,
        _ => null
    };

    public static string Title(CareState state) => state switch
    {
        CareState.Received => "Recibimos tu pedido",
        CareState.InProgress => "Estamos en tu pedido",
        CareState.Delivered => "Pedido entregado",
        _ => "Pedido cancelado"
    };

    private static DateOnly LocalDay(DateTimeOffset at) => DateOnly.FromDateTime(at.ToLocalTime().DateTime);
}

/// <summary>El icono de una categoría de servicios, deducido de su nombre.</summary>
public static class PortalCategoryIcon
{
    private const string Fallback = "ri-hand-heart-line";

    private static readonly (string Root, string Icon)[] Known =
    [
        ("spa", "ri-leaf-line"), ("masaj", "ri-leaf-line"), ("bienestar", "ri-leaf-line"),
        ("parrill", "ri-fire-line"), ("fogata", "ri-fire-line"), ("asador", "ri-fire-line"),
        ("romant", "ri-heart-3-line"), ("románt", "ri-heart-3-line"),
        ("manten", "ri-tools-line"),
        ("toalla", "ri-t-shirt-air-line"), ("blanco", "ri-t-shirt-air-line"), ("lavander", "ri-t-shirt-air-line"),
        ("limpieza", "ri-drop-line"),
        ("asistencia", "ri-customer-service-2-line")
    ];

    public static string For(CategoryTag category)
    {
        if (category.Id == CareFood.Category.Id) return "ri-restaurant-2-line";
        var words = category.Name.Split([' ', '/', ',', '-'], StringSplitOptions.RemoveEmptyEntries);
        return Known.FirstOrDefault(k => words.Any(w => w.StartsWith(k.Root, StringComparison.CurrentCultureIgnoreCase))).Icon ?? Fallback;
    }
}
