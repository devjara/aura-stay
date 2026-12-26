namespace AuraStay.Web.Features.Devices.Registry.Models;

public enum PeripheralKind { NfcReader, Printer58, Printer80, QrScanner }
public enum PeripheralConnection { Usb, Network, Browser }

public enum ReusableTagKind { Luggage, Wristband }
public enum ReusableTagStatus { Available, InUse, Damaged, Lost, Retired }
public enum PlateDestination { Accommodation, Restaurant, CommonArea }

public sealed record PeripheralCard
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Model { get; set; } = "";
    public PeripheralKind Kind { get; set; }
    public PeripheralConnection Connection { get; set; }
    public string IpAddress { get; set; } = "";
    public int Port { get; set; } = 9100;
    public string Station { get; set; } = "Recepción";
    public bool Active { get; set; } = true;
    public bool Connected { get; set; }
    public DateTime? LastHeartbeatAtUtc { get; set; }
    public int UsageToday { get; set; }
    public bool IsPrinter => Kind is PeripheralKind.Printer58 or PeripheralKind.Printer80;
    public string StatusLabel => StatusAt(DateTime.UtcNow);
    public string StatusColor => !Active ? "secondary" : Connected ? "success" : "danger";

    /// <summary>Lo que se sabe del equipo: su última prueba y de cuándo es. No hay una conexión que se vigile.</summary>
    public string StatusAt(DateTime nowUtc) => !Active ? "En pausa"
        : !Connected ? "Sin conexión"
        : LastHeartbeatAtUtc is { } tested ? $"Última prueba correcta: {HardwareLabels.Age(nowUtc - tested)}"
        : "Última prueba correcta";
    public string Icon => IsPrinter ? "ri-printer-line" : Kind == PeripheralKind.NfcReader ? "ri-rfid-line" : "ri-qr-scan-2-line";
    public string UsageLabel => $"{UsageToday} {(IsPrinter ? "tickets impresos" : "lecturas")}";
}

public sealed record ReusableTagRow
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string? Uid { get; set; }
    public ReusableTagKind Kind { get; set; }
    public string Material { get; set; } = "Acrílico / 3D";
    public ReusableTagStatus Status { get; set; }
    public string? AssignmentCode { get; set; }

    /// <summary>La pulsera la lleva una estancia; si no, el código es de un folio de equipaje.</summary>
    public bool AssignedToStay { get; set; }
    public string? GuestName { get; set; }
    public int UseCycles { get; set; }
    public DateTime? LastScannedAtUtc { get; set; }
    public string StatusLabel => Status switch { ReusableTagStatus.Available => "Disponible", ReusableTagStatus.InUse => "En uso", ReusableTagStatus.Damaged => "Dañado", ReusableTagStatus.Lost => "Extraviado", _ => "Dado de baja" };
    public string StatusColor => Status switch { ReusableTagStatus.Available => "success", ReusableTagStatus.InUse => "info", ReusableTagStatus.Damaged => "warning", ReusableTagStatus.Lost => "danger", _ => "secondary" };
    public string KindLabel => Kind == ReusableTagKind.Luggage ? "Tag de equipaje" : "Pulsera NFC";
}

public sealed record FixedPlateRow
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Action { get; set; } = "Concierge & Wi-Fi";
    public PlateDestination Destination { get; set; }
    public string Location { get; set; } = "";
    public string Target { get; set; } = "";
    public int Scans30Days { get; set; }
    public bool Active { get; set; } = true;
}

public sealed record TagBatchRequest(string Prefix, int Start, int Quantity, ReusableTagKind Kind, string Material);
public sealed record HardwareProbeResult(bool Connected, string Message);
public sealed record HardwareKpis(int Connected, int Peripherals, int Tags, int InUse, int Available, int InstalledPlates, int Incidents);
public sealed record HardwareExport(string Code, string Payload);

public static class HardwareLabels
{
    public static readonly string[] Stations = ["Recepción", "Bell Desk", "Restaurante", "Almacén"];
    public static readonly string[] PlateActions = ["Carta Digital", "Concierge & Wi-Fi", "Agenda del Resort"];
    public static string Kind(PeripheralKind kind) => kind switch { PeripheralKind.NfcReader => "Lector NFC USB", PeripheralKind.Printer58 => "Impresora térmica 58 mm", PeripheralKind.Printer80 => "Impresora térmica 80 mm", _ => "Escáner QR" };
    public static string Connection(PeripheralConnection connection) => connection switch { PeripheralConnection.Usb => "USB HID / Teclado", PeripheralConnection.Network => "Red IP (ESC/POS)", _ => "Impresión por navegador" };
    public static string Destination(PlateDestination destination) => destination switch { PlateDestination.Accommodation => "Unidades de alojamiento", PlateDestination.Restaurant => "Restaurantes / Mesas", _ => "Áreas comunes" };
    public static string RelativeTime(DateTime? timestamp)
    {
        if (!timestamp.HasValue) return "Sin lecturas";
        var age = Age(DateTime.UtcNow - timestamp.Value);
        return $"H{age[1..]}";
    }

    /// <summary>«hace 40 seg», «hace 5 min», «hace 3 h», «hace 1 día», «hace 24 días».</summary>
    public static string Age(TimeSpan age) =>
        age.TotalSeconds < 60 ? $"hace {Math.Max(1, (int)age.TotalSeconds)} seg"
        : age.TotalMinutes < 60 ? $"hace {(int)age.TotalMinutes} min"
        : age.TotalHours < 24 ? $"hace {(int)age.TotalHours} h"
        : (int)age.TotalDays == 1 ? "hace 1 día" : $"hace {(int)age.TotalDays} días";
}
