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
    /// Reportes abre Dirección; Reservas sin Reportes abre Reservas. Quien no
    /// tiene ninguno de los dos se queda con el panel general de sus módulos.
    /// </summary>
    public static IReadOnlyList<DashboardView> Available(bool reports, bool bookings)
    {
        var views = new List<DashboardView>();
        if (reports || !bookings) views.Add(DashboardView.Management);
        if (bookings) views.Add(DashboardView.Reservations);
        return views;
    }

    /// <summary>La vista pedida en la dirección si se puede abrir; si no, la primera.</summary>
    public static DashboardView Pick(IReadOnlyList<DashboardView> available, string? requested)
    {
        var asked = requested?.Trim().ToLowerInvariant() switch
        {
            "reservas" => DashboardView.Reservations,
            "direccion" => DashboardView.Management,
            _ => (DashboardView?)null
        };
        return asked is { } view && available.Contains(view) ? view : available[0];
    }

    public static string Slug(DashboardView view) => view == DashboardView.Reservations ? "reservas" : "direccion";

    public static string Label(DashboardView view) => view == DashboardView.Reservations ? "Reservas" : "Dirección";

    public static string Icon(DashboardView view) => view == DashboardView.Reservations ? "ti-door" : "ti-layout-dashboard";
}
