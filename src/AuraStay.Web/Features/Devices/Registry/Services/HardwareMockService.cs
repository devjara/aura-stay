using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Devices.Registry.Models;

namespace AuraStay.Web.Features.Devices.Registry.Services;

/// <summary>Inventario y simuladores locales; no accede a periféricos, red ni persistencia.</summary>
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
        AddPlate("PLC-TBL-04", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 04", "/r/brasa-y-mar/carta", 218);
        AddPlate("PLC-TBL-08", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 08", "/r/brasa-y-mar/carta", 146);
        AddPlate("PLC-BAR-02", "Carta Digital", PlateDestination.Restaurant, "Beach Club · Mesa 02", "/r/beach-club/carta", 193);
        AddPlate("PLC-LOBBY", "Agenda del Resort", PlateDestination.CommonArea, "Lobby · Concierge", "/guest/agenda", 96);
    }
    private void AddPlate(string code, string action, PlateDestination destination, string location, string target, int scans) => _plates.Add(new() { Code = code, Action = action, Destination = destination, Location = location, Target = target, Scans30Days = scans });
    public Task<IReadOnlyList<PeripheralCard>> GetPeripheralsAsync() => Task.FromResult<IReadOnlyList<PeripheralCard>>(_peripherals.ToArray());
    public Task<IReadOnlyList<ReusableTagRow>> GetTagsAsync() => Task.FromResult<IReadOnlyList<ReusableTagRow>>(_tags.ToArray());
    public Task<IReadOnlyList<FixedPlateRow>> GetPlatesAsync() => Task.FromResult<IReadOnlyList<FixedPlateRow>>(_plates.ToArray());
    public Task<HardwareKpis> GetKpisAsync() => Task.FromResult(new HardwareKpis(_peripherals.Count(x => x.Active && x.Connected), _peripherals.Count, _tags.Count(x => x.Status != ReusableTagStatus.Retired), _tags.Count(x => x.Status == ReusableTagStatus.InUse), _tags.Count(x => x.Status == ReusableTagStatus.Available), _plates.Count(x => x.Active), _peripherals.Count(x => x.Active && !x.Connected) + _tags.Count(x => x.Status is ReusableTagStatus.Damaged or ReusableTagStatus.Lost)));
    public Task SavePeripheralAsync(PeripheralCard draft)
    {
        var saved = draft with { Name = InputSanitizer.Text(draft.Name, 120) ?? "", Model = InputSanitizer.Text(draft.Model, 80) ?? "" };
        ValidatePeripheral(saved);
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
        ValidatePeripheral(draft);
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
        var saved = draft with { Code = NormalizeCode(draft.Code), Uid = string.IsNullOrWhiteSpace(draft.Uid) ? null : draft.Uid.Trim().ToUpperInvariant(), Material = InputSanitizer.Text(draft.Material, 60) ?? "" };
        ValidateCode(saved.Code);
        if (saved.Material.Length == 0) throw new InvalidOperationException("Indica el material del tag o pulsera.");
        if (saved.Uid is not null && !Regex.IsMatch(saved.Uid, "^(?:[0-9A-F]{2}:){3,9}[0-9A-F]{2}$")) throw new InvalidOperationException("El UID debe contener entre 4 y 10 bytes hexadecimales separados por dos puntos.");
        if (_tags.Any(x => x.Id != saved.Id && x.Code == saved.Code)) throw new InvalidOperationException("Ese código visible ya está registrado.");
        if (saved.Uid is not null && _tags.Any(x => x.Id != saved.Id && x.Uid == saved.Uid)) throw new InvalidOperationException("Ese UID ya pertenece a otro tag.");
        var index = _tags.FindIndex(x => x.Id == saved.Id);
        if (index >= 0) { if (_tags[index].Status == ReusableTagStatus.InUse && _tags[index].Kind != saved.Kind) throw new InvalidOperationException("Libera el tag antes de cambiar su tipo."); _tags[index] = saved; }
        else { saved.Status = ReusableTagStatus.Available; saved.AssignmentCode = null; saved.GuestName = null; _tags.Insert(0, saved); }
        return Task.CompletedTask;
    }
    public Task<int> CreateTagBatchAsync(TagBatchRequest batch)
    {
        var prefix = NormalizeCode(batch.Prefix);
        if (!Regex.IsMatch(prefix, "^[A-Z][A-Z0-9-]{0,11}$") || batch.Start is < 1 or > 999999 || batch.Quantity is < 1 or > 200 || (long)batch.Start + batch.Quantity - 1 > 999999) throw new InvalidOperationException("Usa un prefijo de hasta 12 caracteres, números del 1 al 999999 y un lote de 1 a 200 tags.");
        var material = InputSanitizer.Text(batch.Material, 60);
        if (string.IsNullOrWhiteSpace(material)) throw new InvalidOperationException("Indica el material del lote.");
        var codes = Enumerable.Range(batch.Start, batch.Quantity).Select(x => $"{prefix}{x:000}").ToArray();
        var duplicate = codes.FirstOrDefault(code => _tags.Any(x => x.Code == code));
        if (duplicate is not null) throw new InvalidOperationException($"El código {duplicate} ya existe. No se creó ningún tag del lote.");
        _tags.InsertRange(0, codes.Select(code => new ReusableTagRow { Code = code, Kind = batch.Kind, Material = material }));
        return Task.FromResult(codes.Length);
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
        var saved = draft with { Code = NormalizeCode(draft.Code), Location = InputSanitizer.Text(draft.Location, 120) ?? "", Target = draft.Target.Trim() };
        ValidateCode(saved.Code);
        if (saved.Location.Length == 0 || !HardwareLabels.PlateActions.Contains(saved.Action)) throw new InvalidOperationException("Completa ubicación y acción de la placa.");
        if (!IsSafeTarget(saved.Target)) throw new InvalidOperationException("Usa una ruta local que empiece con / o una URL HTTPS válida, sin credenciales.");
        if (_plates.Any(x => x.Id != saved.Id && x.Code == saved.Code)) throw new InvalidOperationException("Ese código de placa ya existe.");
        var index = _plates.FindIndex(x => x.Id == saved.Id);
        if (index < 0) _plates.Insert(0, saved); else _plates[index] = saved;
        return Task.CompletedTask;
    }
    public Task SetPlateActiveAsync(Guid id, bool active) { Plate(id).Active = active; return Task.CompletedTask; }
    public Task DeletePlateAsync(Guid id) { _plates.Remove(Plate(id)); return Task.CompletedTask; }
    public static bool IsSafeTarget(string target) => !string.IsNullOrWhiteSpace(target) && !target.Any(char.IsControl) && !target.Contains('\\') && (target.StartsWith('/') && !target.StartsWith("//") || Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo));
    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();
    private static void ValidateCode(string code) { if (!Regex.IsMatch(code, "^[A-Z][A-Z0-9-]{1,23}$")) throw new InvalidOperationException("Usa un código de 2 a 24 caracteres: letras, números y guiones."); }
    private static void ValidatePeripheral(PeripheralCard peripheral)
    {
        if (string.IsNullOrWhiteSpace(peripheral.Name) || !HardwareLabels.Stations.Contains(peripheral.Station)) throw new InvalidOperationException("Completa nombre del equipo y estación.");
        if (peripheral.Connection == PeripheralConnection.Network && (!IPAddress.TryParse(peripheral.IpAddress, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || peripheral.Port is < 1 or > 65535)) throw new InvalidOperationException("Indica una dirección IPv4 válida y un puerto entre 1 y 65535.");
    }
    private PeripheralCard Peripheral(Guid id) => _peripherals.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró el periférico.");
    private ReusableTagRow Tag(Guid id) => _tags.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró el tag.");
    private FixedPlateRow Plate(Guid id) => _plates.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró la placa.");
}
