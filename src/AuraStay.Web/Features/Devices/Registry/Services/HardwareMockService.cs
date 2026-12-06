using System.Security.Cryptography;
using AuraStay.Web.Common.Persistence.Seed;
using AuraStay.Web.Features.Devices.Registry.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;

namespace AuraStay.Web.Features.Devices.Registry.Services;

/// <summary>
/// El inventario con el que nació la pantalla; no accede a periféricos, red ni persistencia.
/// </summary>
/// <remarks>
/// Ya no la sirve: la pantalla lee de <see cref="HardwareService"/>. Sigue como
/// fuente de la semilla y banco de pruebas, con la validación en
/// <see cref="HardwareRules"/>, compartida con el servicio real.
/// </remarks>
public sealed class HardwareMockService
{
    private readonly List<PeripheralCard> _peripherals = [];
    private readonly List<ReusableTagRow> _tags = [];
    private readonly List<FixedPlateRow> _plates = [];

    public HardwareMockService()
    {
        _peripherals.AddRange([
            new() { Name = "Lector NFC Recepción", Model = "ACR122U", Kind = PeripheralKind.NfcReader, Station = "Recepción", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-12), UsageToday = 38 },
            new() { Name = "Tiquetera térmica Bell Desk", Model = "POS-80 · ESC/POS", Kind = PeripheralKind.Printer80, Connection = PeripheralConnection.Network, IpAddress = "192.168.1.81", Station = "Bell Desk", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-8), UsageToday = 14 },
            new() { Name = "Impresora etiquetas Objetos perdidos", Model = "Label-58 · Web Print", Kind = PeripheralKind.Printer58, Connection = PeripheralConnection.Browser, Station = "Almacén", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-20), UsageToday = 9 },
            new() { Name = "Lector QR Hostess", Model = "USB HID · 2D", Kind = PeripheralKind.QrScanner, Station = "Restaurante", Connected = false, LastHeartbeatAtUtc = DateTime.UtcNow.AddMinutes(-42), UsageToday = 22 }
        ]);
        string[] guests = ["Camila T.", "Diego H.", "Sofía M.", "Andrés L.", "Valeria R.", "Roberto M.", "Lucía P."];
        for (var i = 1; i <= 40; i++)
        {
            var wristband = i > 28;
            var used = i <= 10 || i is >= 29 and <= 32;
            var status = used ? ReusableTagStatus.InUse : i is 26 or 38 ? ReusableTagStatus.Damaged : i == 39 ? ReusableTagStatus.Lost : ReusableTagStatus.Available;
            _tags.Add(new() { Code = wristband ? $"W-{i + 172:000}" : $"TAG-{i:000}", Uid = $"04:A2:9F:1C:8B:{i:00}:D7", Kind = wristband ? ReusableTagKind.Wristband : ReusableTagKind.Luggage, Material = wristband ? "Silicón" : i % 2 == 0 ? "PLA / 3D" : "Acrílico", Status = status, AssignmentCode = used ? wristband ? $"AUR-2026-{87 + (i % 5):0000}" : $"EQ-{38 + i:0000}" : null, GuestName = used ? guests[(i - 1) % guests.Length] : null, UseCycles = 12 + i % 30, LastScannedAtUtc = DateTime.UtcNow.AddMinutes(-i * 13) });
        }
        AddPlate("PLC-SUIT-01", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Suite Aura", "/guest/suite-aura", 84);
        AddPlate("PLC-ROOM-02", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Habitación 204", "/guest/room-204", 63);
        AddPlate("PLC-CAB-03", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Cabaña Brisa", "/guest/cabin-brisa", 51);
        AddPlate("PLC-VILL-04", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Villa Palma", "/guest/villa-palma", 105);
        // Las cartas van a la ruta pública real, la misma que arma MenuQr. Antes
        // apuntaban a /r/..., una ruta que nunca existió.
        AddPlate("PLC-TBL-04", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 04", "/" + MenuQr.PathFor(RestaurantSeed.BrasaId), 218);
        AddPlate("PLC-TBL-08", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 08", "/" + MenuQr.PathFor(RestaurantSeed.BrasaId), 146);
        AddPlate("PLC-BAR-02", "Carta Digital", PlateDestination.Restaurant, "Olivo · Mesa 02", "/" + MenuQr.PathFor(RestaurantSeed.OlivoId), 193);
        AddPlate("PLC-LOBBY", "Agenda del Resort", PlateDestination.CommonArea, "Lobby · Concierge", "/guest/agenda", 96);
    }
    private void AddPlate(string code, string action, PlateDestination destination, string location, string target, int scans) => _plates.Add(new() { Code = code, Action = action, Destination = destination, Location = location, Target = target, Scans30Days = scans });
    public Task<IReadOnlyList<PeripheralCard>> GetPeripheralsAsync() => Task.FromResult<IReadOnlyList<PeripheralCard>>(_peripherals.ToArray());
    public Task<IReadOnlyList<ReusableTagRow>> GetTagsAsync() => Task.FromResult<IReadOnlyList<ReusableTagRow>>(_tags.ToArray());
    public Task<IReadOnlyList<FixedPlateRow>> GetPlatesAsync() => Task.FromResult<IReadOnlyList<FixedPlateRow>>(_plates.ToArray());
    public Task<HardwareKpis> GetKpisAsync() => Task.FromResult(new HardwareKpis(_peripherals.Count(x => x.Active && x.Connected), _peripherals.Count, _tags.Count(x => x.Status != ReusableTagStatus.Retired), _tags.Count(x => x.Status == ReusableTagStatus.InUse), _tags.Count(x => x.Status == ReusableTagStatus.Available), _plates.Count(x => x.Active), _peripherals.Count(x => x.Active && !x.Connected) + _tags.Count(x => x.Status is ReusableTagStatus.Damaged or ReusableTagStatus.Lost)));
    public Task SavePeripheralAsync(PeripheralCard draft)
    {
        var saved = HardwareRules.NormalizePeripheral(draft);
        var index = _peripherals.FindIndex(x => x.Id == saved.Id);
        if (index >= 0)
        {
            var previous = _peripherals[index];
            var connectionChanged = previous.Connection != saved.Connection || previous.IpAddress != saved.IpAddress || previous.Port != saved.Port || previous.Kind != saved.Kind;
            if (connectionChanged && (!saved.Connected || !saved.LastHeartbeatAtUtc.HasValue || saved.LastHeartbeatAtUtc <= previous.LastHeartbeatAtUtc.GetValueOrDefault(DateTime.MinValue))) { saved.Connected = false; saved.LastHeartbeatAtUtc = null; }
            _peripherals[index] = saved;
        }
        else _peripherals.Add(saved);
        return Task.CompletedTask;
    }
    public Task SetPeripheralActiveAsync(Guid id, bool active) { Peripheral(id).Active = active; return Task.CompletedTask; }
    public Task<HardwareProbeResult> ProbePeripheralDraftAsync(PeripheralCard draft, bool simulateFailure)
    {
        HardwareRules.ValidatePeripheral(draft);
        draft.Connected = !simulateFailure;
        if (!simulateFailure) draft.LastHeartbeatAtUtc = DateTime.UtcNow;
        return Task.FromResult(new HardwareProbeResult(!simulateFailure, simulateFailure ? "Sin respuesta. Revisa conexión y alimentación (simulado)." : "Conexión correcta · Respuesta en 128 ms (simulada)."));
    }
    public Task<HardwareProbeResult> TestPeripheralAsync(Guid id, bool simulateFailure = false)
    {
        var peripheral = Peripheral(id);
        if (!peripheral.Active) throw new InvalidOperationException("Activa el equipo antes de probarlo.");
        peripheral.Connected = !simulateFailure;
        if (!simulateFailure) { peripheral.LastHeartbeatAtUtc = DateTime.UtcNow; peripheral.UsageToday++; }
        return Task.FromResult(new HardwareProbeResult(!simulateFailure, simulateFailure ? "El equipo no respondió (simulación)." : peripheral.IsPrinter ? "Ticket de prueba generado (simulado)." : $"Lectura simulada correcta · {(peripheral.Kind == PeripheralKind.NfcReader ? "UID 04:A2:9F:1C:8B:41:D7" : "TAG-001")} · Beep OK."));
    }
    public Task<string> SimulateUidAsync()
    {
        var bytes = RandomNumberGenerator.GetBytes(7); bytes[0] = 4;
        return Task.FromResult(string.Join(":", bytes.Select(x => x.ToString("X2"))));
    }
    public Task SaveTagAsync(ReusableTagRow draft)
    {
        var saved = HardwareRules.NormalizeTag(draft);
        if (_tags.Any(x => x.Id != saved.Id && x.Code == saved.Code)) throw new InvalidOperationException("Ese código visible ya está registrado.");
        if (saved.Uid is not null && _tags.Any(x => x.Id != saved.Id && x.Uid == saved.Uid)) throw new InvalidOperationException("Ese UID ya pertenece a otro tag.");
        var index = _tags.FindIndex(x => x.Id == saved.Id);
        if (index >= 0) { if (_tags[index].Status == ReusableTagStatus.InUse && _tags[index].Kind != saved.Kind) throw new InvalidOperationException("Libera el tag antes de cambiar su tipo."); _tags[index] = saved; }
        else { saved.Status = ReusableTagStatus.Available; saved.AssignmentCode = null; saved.GuestName = null; _tags.Insert(0, saved); }
        return Task.CompletedTask;
    }
    public Task<int> CreateTagBatchAsync(TagBatchRequest batch)
    {
        var (codes, material) = HardwareRules.BatchCodes(batch);
        var duplicate = codes.FirstOrDefault(code => _tags.Any(x => x.Code == code));
        if (duplicate is not null) throw new InvalidOperationException($"El código {duplicate} ya existe. No se creó ningún tag del lote.");
        _tags.InsertRange(0, codes.Select(code => new ReusableTagRow { Code = code, Kind = batch.Kind, Material = material }));
        return Task.FromResult(codes.Count);
    }
    public Task ReleaseTagAsync(Guid id)
    {
        var tag = Tag(id);
        if (tag.Status != ReusableTagStatus.InUse) throw new InvalidOperationException("Este tag no está asignado.");
        tag.Status = ReusableTagStatus.Available; tag.AssignmentCode = null; tag.GuestName = null; tag.UseCycles++; tag.LastScannedAtUtc = DateTime.UtcNow;
        return Task.CompletedTask;
    }
    public Task ChangeTagStatusAsync(Guid id, ReusableTagStatus status)
    {
        var tag = Tag(id);
        if (tag.Status == ReusableTagStatus.InUse) throw new InvalidOperationException("Libera primero la asignación actual del tag.");
        if (status == ReusableTagStatus.InUse) throw new InvalidOperationException("Las asignaciones se realizan desde el módulo de operación correspondiente.");
        tag.Status = status;
        return Task.CompletedTask;
    }
    public Task SavePlateAsync(FixedPlateRow draft)
    {
        var saved = HardwareRules.NormalizePlate(draft);
        if (_plates.Any(x => x.Id != saved.Id && x.Code == saved.Code)) throw new InvalidOperationException("Ese código de placa ya existe.");
        var index = _plates.FindIndex(x => x.Id == saved.Id);
        if (index < 0) _plates.Insert(0, saved); else _plates[index] = saved;
        return Task.CompletedTask;
    }
    public Task SetPlateActiveAsync(Guid id, bool active) { Plate(id).Active = active; return Task.CompletedTask; }
    public Task DeletePlateAsync(Guid id) { _plates.Remove(Plate(id)); return Task.CompletedTask; }
    public static bool IsSafeTarget(string target) => HardwareRules.IsSafeTarget(target);
    private PeripheralCard Peripheral(Guid id) => _peripherals.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró el periférico.");
    private ReusableTagRow Tag(Guid id) => _tags.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró el tag.");
    private FixedPlateRow Plate(Guid id) => _plates.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró la placa.");
}
