using AuraStay.Web.Features.Luggage.LostProperty.Models;

namespace AuraStay.Web.Features.Luggage.LostProperty.Services;

/// <summary>
/// Los objetos de muestra con los que nació la pantalla.
/// </summary>
/// <remarks>
/// Ya no la sirve: la pantalla lee de <see cref="LostPropertyService"/>. Sigue
/// existiendo como <b>fuente de la semilla</b> —<c>DatabaseSeeder</c> la
/// construye con <c>new</c>— y como banco de pruebas. Las reglas no están
/// aquí sino en <see cref="LostPropertyRules"/>, compartidas con el servicio
/// real, para que las pruebas de este mock cubran también lo que se ejecuta.
/// </remarks>
public sealed class LostPropertyMockService
{
    private readonly List<LostPropertyCard> _items = [];
    private int _nextCode = 120;
    private readonly RecentPropertyStay[] _stays =
    [
        new("AUR-2026-0087", "Camila Toledo", "Suite Aura", "camila@example.com", "+52 998 555 0187"),
        new("AUR-2026-0091", "Diego Herrera", "Habitación 204", "diego@example.com", "+52 998 555 0191"),
        new("AUR-2026-0093", "Sofía Martínez", "Cabaña Brisa", "sofia@example.com", "+52 998 555 0193"),
        new("AUR-2026-0095", "Andrés Luna", "Villa Palma", "andres@example.com", "+52 998 555 0195"),
        new("AUR-2026-0098", "Valeria Ríos", "Loft Marea", "valeria@example.com", "+52 998 555 0198")
    ];

    public LostPropertyMockService()
    {
        Add(112, "Cargador USB-C Apple", "Electrónica", "Suite Aura", false, "Mariana López", 2, PropertyStatus.Found, 0);
        Add(113, "Lentes de sol Ray-Ban", "Ropa y Accesorios", "Beach Club", true, "Luis Méndez", 27, PropertyStatus.Notified, 1);
        Add(114, "Pasaporte y cartera de piel", "Documentos / Valor", "Habitación 204", false, "Ana Torres", 4, PropertyStatus.Found, 1, true);
        Add(115, "Reloj deportivo Garmin", "Joyería", "Cabaña Brisa", false, "Pedro Ruiz", 9, PropertyStatus.Notified, 2, true);
        Add(116, "Chamarra ligera azul", "Ropa y Accesorios", "Villa Palma", false, "Ana Torres", 3, PropertyStatus.Claimed, 3);
        Add(117, "Audífonos inalámbricos", "Electrónica", "Loft Marea", false, "Mariana López", 1, PropertyStatus.Found, 4);
        Add(118, "Sombrero de palma", "Ropa y Accesorios", "Alberca Principal", true, "Luis Méndez", 35, PropertyStatus.Found, null);
        Add(119, "Botella térmica verde", "Otros", "Restaurante", true, "Elena Cruz", 40, PropertyStatus.Disposed, null);
        _items[0].Photo = PropertyOptions.Photos[0];
        _items[1].Photo = PropertyOptions.Photos[1];
        _items[5].Photo = PropertyOptions.Photos[2];
    }

    private void Add(int code, string description, string category, string location, bool common, string staff, int age, PropertyStatus status, int? stay, bool valuable = false)
    {
        var guest = stay.HasValue ? _stays[stay.Value] : null;
        _items.Add(new LostPropertyCard { Code = $"OP-{code:0000}", Description = description, Category = category, Location = location, CommonArea = common, FoundBy = staff,
            FoundAt = DateTime.Now.AddDays(-age), Status = status, HighValue = valuable, Storage = valuable ? "Caja Fuerte" : $"Estante B · Bolsa {code - 100}",
            StayCode = guest?.Code, GuestName = guest?.Guest, Email = guest?.Email, Phone = guest?.Phone,
            NotifiedAtUtc = status is PropertyStatus.Notified or PropertyStatus.Claimed ? DateTime.UtcNow.AddDays(-1) : null,
            ClaimedAtUtc = status == PropertyStatus.Claimed ? DateTime.UtcNow : null,
            DisposedAtUtc = status == PropertyStatus.Disposed ? DateTime.UtcNow.AddDays(-1) : null,
            DisposalReason = status == PropertyStatus.Disposed ? "Donación autorizada al concluir el plazo de resguardo." : null });
    }

    public Task<IReadOnlyList<LostPropertyCard>> GetItemsAsync() => Task.FromResult<IReadOnlyList<LostPropertyCard>>(_items.ToArray());
    public Task<IReadOnlyList<RecentPropertyStay>> GetRecentStaysAsync() => Task.FromResult<IReadOnlyList<RecentPropertyStay>>(_stays);
    public Task<LostPropertyCard?> FindAsync(string code) => Task.FromResult(_items.FirstOrDefault(x => x.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase)));
    public Task<LostPropertyCard> SaveAsync(LostPropertyCard draft)
    {
        var saved = LostPropertyRules.Normalize(draft, PropertyOptions.Units, DateTime.Now);
        if (saved.Code.Length == 0) { saved.Code = $"OP-{_nextCode++:0000}"; _items.Insert(0, saved); }
        else { var index = _items.FindIndex(x => x.Code == saved.Code); if (index < 0) throw new InvalidOperationException("No se encontró el objeto."); _items[index] = saved; }
        return Task.FromResult(saved);
    }
    public Task NotifyAsync(string code, string channel, string message)
    {
        var item = Require(code);
        var clean = LostPropertyRules.NormalizeNotice(item, channel, message);
        item.Status = PropertyStatus.Notified; item.NotifiedAtUtc = DateTime.UtcNow; item.NotificationChannel = channel; item.NotificationMessage = clean;
        return Task.CompletedTask;
    }
    public Task ClaimAsync(string code, string method, string receiver, string identification, string notes)
    {
        var item = Require(code);
        var (who, id, note) = LostPropertyRules.NormalizeClaim(item, method, receiver, identification, notes);
        item.Status = PropertyStatus.Claimed; item.ClaimedAtUtc = DateTime.UtcNow; item.DeliveryMethod = method; item.Receiver = who; item.Identification = id; item.Notes = note;
        return Task.CompletedTask;
    }
    public Task DisposeAsync(string code, string reason)
    {
        var item = Require(code);
        var clean = LostPropertyRules.NormalizeDisposal(item, reason, DateTime.Now);
        item.Status = PropertyStatus.Disposed; item.DisposedAtUtc = DateTime.UtcNow; item.DisposalReason = clean;
        return Task.CompletedTask;
    }
    private LostPropertyCard Require(string code) => _items.FirstOrDefault(x => x.Code == code) ?? throw new InvalidOperationException("No se encontró el objeto.");
}
