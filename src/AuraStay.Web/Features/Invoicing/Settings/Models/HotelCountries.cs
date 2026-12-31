using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Los países donde puede estar un hotel, tengan o no sus reglas hechas.</summary>
public static class HotelCountries
{
    public static readonly IReadOnlyList<(string Iso, string Name)> All =
    [
        ("AR", "Argentina"), ("BO", "Bolivia"), ("BR", "Brasil"), ("CL", "Chile"), ("CO", "Colombia"), ("CR", "Costa Rica"), ("EC", "Ecuador"),
        ("SV", "El Salvador"), ("ES", "España"), ("GT", "Guatemala"), ("HN", "Honduras"), ("MX", "México"), ("NI", "Nicaragua"), ("PA", "Panamá"),
        ("PY", "Paraguay"), ("PE", "Perú"), ("DO", "República Dominicana"), ("UY", "Uruguay"), ("VE", "Venezuela")
    ];

    /// <summary>Donde puede vivir un cliente: estos y los del selector de teléfono.</summary>
    public static readonly IReadOnlyList<(string Iso, string Name)> Residences =
        [.. All.Concat(PhoneCountries.All.Where(p => p.Iso != PhoneCountries.OtherIso).Select(p => (p.Iso, p.Name))).DistinctBy(c => c.Item1).OrderBy(c => c.Item2, StringComparer.Create(Hospitality.Bookings.Models.Money.Culture, true))];

    public static bool Has(string? iso) => All.Any(c => c.Iso == iso);

    public static string NameOf(string iso) => Residences.FirstOrDefault(c => c.Iso == iso).Name ?? iso;
}
