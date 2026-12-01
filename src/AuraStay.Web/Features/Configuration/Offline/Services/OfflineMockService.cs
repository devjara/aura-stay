using System.Globalization;
using System.Net;
using System.Text.Json;
using AuraStay.Web.Features.Configuration.Offline.Models;

namespace AuraStay.Web.Features.Configuration.Offline.Services;

/// <summary>Un escenario por página. No accede a la red, al disco ni a otra base de datos.</summary>
public sealed class OfflineMockService
{
    private NetworkDraft _configuration = new();
    private bool _internetAvailable = true;
    private readonly List<OutboundEventRow> _events = [];
    private readonly List<BackupHistoryRow> _backups = [];
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private decimal _usedGb = 184;

    public OfflineMockService()
    {
        var now = DateTime.Now;
        _events.Add(new(Guid.NewGuid(), now.AddMinutes(-32), OutboundKind.Ical,
            "Exportar bloqueo de Cabaña Coral a Booking.com", "AUR-2026-0087", "Booking.com · iCal",
            "{\"event\":\"availability.blocked\",\"unit\":\"cabana-coral\",\"reference\":\"AUR-2026-0087\"}")
            { State = OutboundState.Synced, Attempts = 1, CompletedAt = now.AddMinutes(-31), Message = "Exportación aceptada." });
        _events.Add(new(Guid.NewGuid(), now.AddMinutes(-14), OutboundKind.Webhook,
            "Aviso WhatsApp de ficha de llegada", "AUR-2026-0091", "n8n · ficha de llegada",
            "{\"event\":\"guest.arrival_sheet\",\"reference\":\"AUR-2026-0091\"}")
            { State = OutboundState.Error, Attempts = 2, Message = "HTTP 503 · destino temporalmente no disponible." });
        _events.Add(new(Guid.NewGuid(), now.AddMinutes(-6), OutboundKind.Email,
            "Confirmación de reserva", "AUR-2026-0092", "Correo transaccional",
            "{\"event\":\"booking.confirmed\",\"reference\":\"AUR-2026-0092\"}"));
        for (var day = 0; day < 4; day++)
            _backups.Add(new(Guid.NewGuid(), now.Date.AddDays(-day).AddHours(6),
                "Disco Local + R2", "Automático", "BD + Medios", 42.6m));
    }

    public Task<OfflineSnapshot> GetSnapshotAsync() => Task.FromResult(new OfflineSnapshot(
        _configuration with { }, _internetAvailable, _events.Select(x => x with { }).ToArray(), _backups.ToArray(), _usedGb));

    public static string? Validate(NetworkDraft draft)
    {
        if (!Enum.IsDefined(draft.Mode)) return "Selecciona un modo de operación válido.";
        var parts = draft.ServerIp.Split('.');
        if (parts.Length != 4 || parts.Any(x => !byte.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out _)) ||
            !(parts[0] == "10" || (parts[0] == "192" && parts[1] == "168")))
            return "La IP debe ser privada: 192.168.x.x o 10.x.x.x.";
        if (!Uri.TryCreate(draft.LocalDomain, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || !uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
            uri.Host.Length <= 6 || IPAddress.TryParse(uri.Host, out _) || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 || !uri.IsDefaultPort)
            return "Usa un dominio local, por ejemplo http://aura.local, sin puerto ni rutas.";
        if (draft.Port is < 1 or > 65535) return "El puerto debe estar entre 1 y 65535.";
        if (draft.PlateBase is not ("automatic" or "local")) return "Selecciona una URL base válida.";
        if (string.IsNullOrWhiteSpace(draft.DiskPath) || draft.DiskPath.Length > 240 || draft.DiskPath.Any(char.IsControl) ||
            !(draft.DiskPath.StartsWith("/mnt/", StringComparison.Ordinal) ||
              (draft.DiskPath.Length > 3 && char.IsAsciiLetter(draft.DiskPath[0]) && draft.DiskPath[1..3] == @":\")))
            return @"Indica una ruta absoluta, como D:\AuraStayData o /mnt/aurastay-hdd.";
        if (!TimeOnly.TryParseExact(draft.DailyTime, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return "Indica una hora diaria válida.";
        return null;
    }

    public Task SaveConfigurationAsync(NetworkDraft draft)
    {
        if (Validate(draft) is { } error) throw new InvalidOperationException(error);
        _configuration = draft with { };
        return Task.CompletedTask;
    }

    public Task SetInternetAsync(bool available)
    {
        if (_internetAvailable == available) return Task.CompletedTask;
        _internetAvailable = available;
        if (!available && _configuration.Mode != OperationMode.Closed)
        {
            AddEvent(OutboundKind.Ical, "Actualizar disponibilidad de Suite Poniente", "AUR-2026-0093", "Booking.com · iCal");
            AddEvent(OutboundKind.Webhook, "Aviso WhatsApp de ficha de llegada", "AUR-2026-0094", "n8n · WhatsApp");
        }
        return Task.CompletedTask;
    }

    private void AddEvent(OutboundKind kind, string description, string reference, string destination) =>
        _events.Add(new(Guid.NewGuid(), DateTime.Now, kind, description, reference, destination,
            JsonSerializer.Serialize(new { reference, kind = kind.ToString(), direction = "outbound", source = "primary-database" })));

    /// <summary>Envía una vez por id; un corte durante la espera no consume intentos.</summary>
    public async Task<bool> RetryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            var item = _events.Single(x => x.Id == id);
            if (item.State == OutboundState.Synced) return false;
            if (!_internetAvailable || _configuration.Mode == OperationMode.Closed)
                throw new InvalidOperationException("La salida externa está pausada. El evento se conserva en la cola.");
            if (item.Attempts >= 5) throw new InvalidOperationException("Se alcanzó el límite de cinco intentos.");
            await Task.Delay(450, cancellationToken);
            if (!_internetAvailable || _configuration.Mode == OperationMode.Closed) return false;
            item.Attempts++;
            item.State = OutboundState.Synced;
            item.CompletedAt = DateTime.Now;
            item.Message = "HTTP 200 · entrega aceptada. Clave de idempotencia: " + item.Id;
            return true;
        }
        finally { _sendLock.Release(); }
    }

    public async Task<BackupHistoryRow> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        if (_configuration.Mode == OperationMode.Cloud && !_internetAvailable)
            throw new InvalidOperationException("La base en nube no es accesible durante el corte. Usa la hoja diaria ya disponible.");
        await Task.Delay(650, cancellationToken);
        if (_usedGb + 42.6m > 1000) throw new InvalidOperationException("El disco no tiene espacio para otro respaldo.");
        var backup = new BackupHistoryRow(Guid.NewGuid(), DateTime.Now, "Disco Local", "Manual", "BD + Medios", 42.6m);
        _backups.Insert(0, backup);
        _usedGb += backup.SizeGb;
        if (_configuration.CloudReplica && _configuration.Mode != OperationMode.Closed)
            AddEvent(OutboundKind.Replication, "Replicar copia cifrada del respaldo a R2/S3", backup.Id.ToString("N"), "R2/S3 · copia cifrada");
        return backup;
    }

    public Task<string> ProbeLanAsync(NetworkDraft draft)
    {
        if (Validate(draft) is { } error) throw new InvalidOperationException(error);
        return Task.FromResult($"{draft.LocalDomain}:{draft.Port} · respuesta LAN en 2 ms.");
    }
    public Task<string> ProbeDiskAsync(NetworkDraft draft)
    {
        if (Validate(draft) is { } error) throw new InvalidOperationException(error);
        return Task.FromResult($"{draft.DiskPath} · escritura y lectura verificadas en el escenario de prueba.");
    }
    public Task<IReadOnlyList<DailyOperationRow>> GetDailyOperationsAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        return Task.FromResult<IReadOnlyList<DailyOperationRow>>([
            new("AUR-2026-0091", "Sofía Castro", "Cabaña Coral", "Llegada", today, today.AddDays(3)),
            new("AUR-2026-0087", "Camila Castro", "Suite Poniente", "Salida", today.AddDays(-3), today),
            new("AUR-2026-0092", "Luis Méndez", "Unidad Jardín", "Ocupada", today.AddDays(-1), today.AddDays(2))]);
    }
}
