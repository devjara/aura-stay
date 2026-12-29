using AuraStay.Web.Features.Dashboard.Models;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// Qué vistas del panel puede abrir cada quien y con cuál abre. La vista sale
/// de los permisos y la elección viaja en la dirección, no en la base.
/// </summary>
public static class DashboardViews
{
    public const string Query = "vista";

    /// <summary>
    /// Reportes abre Dirección; Reservas sin Reportes abre Reservas; solo
    /// Restaurante abre Restaurante, y solo Limpieza, Limpieza. Quien no tiene ninguno se queda con el
    /// panel general de sus módulos.
    /// </summary>
    public static IReadOnlyList<DashboardView> Available(bool reports, bool bookings, bool restaurant, bool cleaning = false)
    {
        var views = new List<DashboardView>();
        if (reports || (!bookings && !restaurant && !cleaning)) views.Add(DashboardView.Management);
        if (bookings) views.Add(DashboardView.Reservations);
        if (restaurant) views.Add(DashboardView.Restaurant);
        if (cleaning) views.Add(DashboardView.Cleaning);
        return views;
    }

    /// <summary>La vista pedida en la dirección si se puede abrir; si no, la primera.</summary>
    public static DashboardView Pick(IReadOnlyList<DashboardView> available, string? requested)
    {
        var asked = requested?.Trim().ToLowerInvariant() switch
        {
            "reservas" => DashboardView.Reservations,
            "direccion" => DashboardView.Management,
            "restaurante" => DashboardView.Restaurant,
            "limpieza" => DashboardView.Cleaning,
            _ => (DashboardView?)null
        };
        return asked is { } view && available.Contains(view) ? view : available[0];
    }

    public static string Slug(DashboardView view) => view switch
    {
        DashboardView.Reservations => "reservas",
        DashboardView.Restaurant => "restaurante",
        DashboardView.Cleaning => "limpieza",
        _ => "direccion"
    };

    public static string Label(DashboardView view) => view switch
    {
        DashboardView.Reservations => "Reservas",
        DashboardView.Restaurant => "Restaurante",
        DashboardView.Cleaning => "Limpieza",
        _ => "Dirección"
    };

    public static string Icon(DashboardView view) => view switch
    {
        DashboardView.Reservations => "ti-door",
        DashboardView.Restaurant => "ti-tools-kitchen-2",
        DashboardView.Cleaning => "ti-sparkles",
        _ => "ti-layout-dashboard"
    };
}
