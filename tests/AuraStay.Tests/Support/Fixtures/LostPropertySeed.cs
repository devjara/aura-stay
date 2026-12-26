using AuraStay.Web.Features.Luggage.LostProperty.Models;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Los objetos perdidos que se siembran en la base de pruebas.</summary>
public static class LostPropertySeed
{
    private static readonly RecentPropertyStay[] Stays =
    [
        new("AUR-2026-0087", "Camila Toledo", "Suite Aura", "camila@example.com", "+52 998 555 0187"),
        new("AUR-2026-0091", "Diego Herrera", "Habitación 204", "diego@example.com", "+52 998 555 0191"),
        new("AUR-2026-0093", "Sofía Martínez", "Cabaña Brisa", "sofia@example.com", "+52 998 555 0193"),
        new("AUR-2026-0095", "Andrés Luna", "Villa Palma", "andres@example.com", "+52 998 555 0195"),
        new("AUR-2026-0098", "Valeria Ríos", "Loft Marea", "valeria@example.com", "+52 998 555 0198")
    ];

    /// <summary>Los ocho hallazgos, con las fechas contadas desde hoy.</summary>
    public static IReadOnlyList<LostPropertyCard> Items()
    {
        List<LostPropertyCard> items = [];
        Add(items, 112, "Cargador USB-C Apple", "Electrónica", "Suite Aura", false, "Mariana López", 2, PropertyStatus.Found, 0);
        Add(items, 113, "Lentes de sol Ray-Ban", "Ropa y Accesorios", "Beach Club", true, "Luis Méndez", 27, PropertyStatus.Notified, 1);
        Add(items, 114, "Pasaporte y cartera de piel", "Documentos / Valor", "Habitación 204", false, "Ana Torres", 4, PropertyStatus.Found, 1, true);
        Add(items, 115, "Reloj deportivo Garmin", "Joyería", "Cabaña Brisa", false, "Pedro Ruiz", 9, PropertyStatus.Notified, 2, true);
        Add(items, 116, "Chamarra ligera azul", "Ropa y Accesorios", "Villa Palma", false, "Ana Torres", 3, PropertyStatus.Claimed, 3);
        Add(items, 117, "Audífonos inalámbricos", "Electrónica", "Loft Marea", false, "Mariana López", 1, PropertyStatus.Found, 4);
        Add(items, 118, "Sombrero de palma", "Ropa y Accesorios", "Alberca Principal", true, "Luis Méndez", 35, PropertyStatus.Found, null);
        Add(items, 119, "Botella térmica verde", "Otros", "Restaurante", true, "Elena Cruz", 40, PropertyStatus.Disposed, null);
        items[0].Photo = LostPropertySamples.Photos[0];
        items[1].Photo = LostPropertySamples.Photos[1];
        items[5].Photo = LostPropertySamples.Photos[2];
        return items;
    }

    private static void Add(List<LostPropertyCard> items, int code, string description, string category, string location, bool common, string staff, int age, PropertyStatus status, int? stay, bool valuable = false)
    {
        var guest = stay.HasValue ? Stays[stay.Value] : null;
        items.Add(new LostPropertyCard { Code = $"OP-{code:0000}", Description = description, Category = LostTags.Named(category), Location = location, CommonArea = common, FoundBy = staff,
            FoundAt = DateTime.Now.AddDays(-age), Status = status, HighValue = valuable, Storage = valuable ? "Caja Fuerte" : $"Estante B · Bolsa {code - 100}",
            StayCode = guest?.Code, GuestName = guest?.Guest, Email = guest?.Email, Phone = guest?.Phone,
            NotifiedAtUtc = status is PropertyStatus.Notified or PropertyStatus.Claimed ? DateTime.UtcNow.AddDays(-1) : null,
            ClaimedAtUtc = status == PropertyStatus.Claimed ? DateTime.UtcNow : null,
            DisposedAtUtc = status == PropertyStatus.Disposed ? DateTime.UtcNow.AddDays(-1) : null,
            DisposalReason = status == PropertyStatus.Disposed ? "Donación autorizada al concluir el plazo de resguardo." : null });
    }
}
