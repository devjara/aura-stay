using AuraStay.Web.Features.Devices.Registry.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Los periféricos, las pulseras y las placas que se siembran en la base de pruebas.</summary>
public static class HardwareSeed
{
    public const string WristbandMaterial = "Silicón";

    public static readonly IReadOnlyList<string> Wristbands = [.. Enumerable.Range(201, 12).Select(n => $"W-{n}")];

    public static IReadOnlyList<PeripheralCard> Peripherals() =>
        [
            new() { Name = "Lector NFC Recepción", Model = "ACR122U", Kind = PeripheralKind.NfcReader, Station = "Recepción", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-12), UsageToday = 38 },
            new() { Name = "Tiquetera térmica Bell Desk", Model = "POS-80 · ESC/POS", Kind = PeripheralKind.Printer80, Connection = PeripheralConnection.Network, IpAddress = "192.168.1.81", Station = "Bell Desk", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-8), UsageToday = 14 },
            new() { Name = "Impresora etiquetas Objetos perdidos", Model = "Label-58 · Web Print", Kind = PeripheralKind.Printer58, Connection = PeripheralConnection.Browser, Station = "Almacén", Connected = true, LastHeartbeatAtUtc = DateTime.UtcNow.AddSeconds(-20), UsageToday = 9 },
            new() { Name = "Lector QR Hostess", Model = "USB HID · 2D", Kind = PeripheralKind.QrScanner, Station = "Restaurante", Connected = false, LastHeartbeatAtUtc = DateTime.UtcNow.AddMinutes(-42), UsageToday = 22 }
        ];

    public static readonly IReadOnlyList<FixedPlateRow> Plates =
    [
        Plate("PLC-SUIT-01", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Suite Aura", "/guest/suite-aura"),
        Plate("PLC-ROOM-02", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Habitación 204", "/guest/room-204"),
        Plate("PLC-CAB-03", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Cabaña Brisa", "/guest/cabin-brisa"),
        Plate("PLC-VILL-04", "Concierge & Wi-Fi", PlateDestination.Accommodation, "Villa Palma", "/guest/villa-palma"),
        Plate("PLC-TBL-04", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 04", "/" + MenuQr.PathFor(RestaurantSeed.BrasaId)),
        Plate("PLC-TBL-08", "Carta Digital", PlateDestination.Restaurant, "Brasa & Mar · Mesa 08", "/" + MenuQr.PathFor(RestaurantSeed.BrasaId)),
        Plate("PLC-BAR-02", "Carta Digital", PlateDestination.Restaurant, "Olivo · Mesa 02", "/" + MenuQr.PathFor(RestaurantSeed.OlivoId)),
        Plate("PLC-LOBBY", "Agenda del Resort", PlateDestination.CommonArea, "Lobby · Concierge", "/guest/agenda")
    ];

    private static FixedPlateRow Plate(string code, string action, PlateDestination destination, string location, string target) =>
        new() { Code = code, Action = action, Destination = destination, Location = location, Target = target };
}
