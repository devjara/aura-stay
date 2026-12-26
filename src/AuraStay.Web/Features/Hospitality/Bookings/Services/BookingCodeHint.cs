using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Las letras de los códigos de reserva del negocio, para los textos de ayuda de los buscadores.
/// </summary>
public sealed class BookingCodeHint
{
    /// <summary>El nombre del valor en cascada que reparte el diseño principal.</summary>
    public const string CascadeName = "BookingCodeExample";

    /// <summary>Lo que se enseña en un buscador: <c>AUR-…</c>. Vacío hasta que se lee la propiedad.</summary>
    public string Example { get; private set; } = "";

    public event Action? Changed;

    public void Set(BookingCodeFormat format)
    {
        var example = $"{format.Letters}-…";
        if (example == Example)
            return;

        Example = example;
        Changed?.Invoke();
    }
}
