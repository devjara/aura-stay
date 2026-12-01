using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Devices.Registry.Models;

namespace AuraStay.Web.Features.Devices.Registry.Services;

/// <summary>
/// Las reglas de Dispositivos que comparten el mock y el servicio sobre SQL.
/// </summary>
/// <remarks>
/// Mismo motivo que <c>LostPropertyRules</c> y <c>NotificationRules</c>: escritas
/// una vez, las pruebas del mock cubren también lo que se ejecuta.
/// </remarks>
public static partial class HardwareRules
{
    /// <summary>
    /// Los puertos que se pueden probar en una impresora de red.
    /// </summary>
    /// <remarks>
    /// RAW/JetDirect, LPD e IPP. Probar «cualquier IP y cualquier puerto»
    /// convertiría el formulario en un escáner de la red interna.
    /// </remarks>
    public static readonly int[] PrinterPorts = [9100, 515, 631];

    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    public static void ValidateCode(string code)
    {
        if (!CodePattern().IsMatch(code))
            throw new InvalidOperationException("Usa un código de 2 a 24 caracteres: letras, números y guiones.");
    }

    // ──────────────────────────── periféricos ────────────────────────────

    public static PeripheralCard NormalizePeripheral(PeripheralCard draft)
    {
        var clean = draft with
        {
            Name = InputSanitizer.Text(draft.Name, 120)?.Trim() ?? "",
            Model = InputSanitizer.Text(draft.Model, 80)?.Trim() ?? "",
            IpAddress = draft.IpAddress.Trim()
        };

        ValidatePeripheral(clean);
        return clean;
    }

    public static void ValidatePeripheral(PeripheralCard peripheral)
    {
        if (string.IsNullOrWhiteSpace(peripheral.Name) || !HardwareLabels.Stations.Contains(peripheral.Station))
            throw new InvalidOperationException("Completa nombre del equipo y estación.");

        if (peripheral.Connection == PeripheralConnection.Network
            && (!IPAddress.TryParse(peripheral.IpAddress, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || peripheral.Port is < 1 or > 65535))
            throw new InvalidOperationException("Indica una dirección IPv4 válida y un puerto entre 1 y 65535.");
    }

    /// <summary>
    /// Si se puede abrir una conexión de prueba contra esta impresora.
    /// </summary>
    /// <remarks>
    /// Solo IPs de red local y solo puertos de impresión. Es lo contrario que
    /// en los webhooks, a propósito: allí el destino tiene que estar en
    /// Internet, aquí la impresora tiene que estar en la red del hotel.
    /// </remarks>
    public static void ValidatePrinterProbe(string ipAddress, int port)
    {
        if (!IPAddress.TryParse(ipAddress, out var ip) || !IsPrivateIPv4(ip))
            throw new InvalidOperationException("Solo se prueban impresoras de la red local (10.x, 172.16–31.x o 192.168.x).");

        if (!PrinterPorts.Contains(port))
            throw new InvalidOperationException("Solo se prueban los puertos de impresión 9100, 515 o 631.");
    }

    public static bool IsPrivateIPv4(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork)
            return false;

        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }

    // ──────────────────────────── tags ────────────────────────────

    public static ReusableTagRow NormalizeTag(ReusableTagRow draft)
    {
        var clean = draft with
        {
            Code = NormalizeCode(draft.Code),
            Uid = string.IsNullOrWhiteSpace(draft.Uid) ? null : draft.Uid.Trim().ToUpperInvariant(),
            Material = InputSanitizer.Text(draft.Material, 60)?.Trim() ?? ""
        };

        ValidateCode(clean.Code);

        if (clean.Material.Length == 0)
            throw new InvalidOperationException("Indica el material del tag o pulsera.");

        if (clean.Uid is not null && !UidPattern().IsMatch(clean.Uid))
            throw new InvalidOperationException("El UID debe contener entre 4 y 10 bytes hexadecimales separados por dos puntos.");

        return clean;
    }

    /// <summary>
    /// Los códigos de un lote, ya validados.
    /// </summary>
    /// <remarks>
    /// El número va con <b>dos dígitos como mínimo</b> (<c>TAG-41</c>), que es
    /// como están grabados los cuarenta del guardaequipaje. Con tres
    /// (<c>TAG-041</c>), el orden alfabético lo colocaría entre <c>TAG-04</c> y
    /// <c>TAG-05</c>.
    /// </remarks>
    public static (IReadOnlyList<string> Codes, string Material) BatchCodes(TagBatchRequest batch)
    {
        var prefix = NormalizeCode(batch.Prefix);

        if (!PrefixPattern().IsMatch(prefix) || batch.Start is < 1 or > 999999 || batch.Quantity is < 1 or > 200 || (long)batch.Start + batch.Quantity - 1 > 999999)
            throw new InvalidOperationException("Usa un prefijo de hasta 12 caracteres, números del 1 al 999999 y un lote de 1 a 200 tags.");

        var material = InputSanitizer.Text(batch.Material, 60)?.Trim();
        if (string.IsNullOrWhiteSpace(material))
            throw new InvalidOperationException("Indica el material del lote.");

        return ([.. Enumerable.Range(batch.Start, batch.Quantity).Select(x => $"{prefix}{x:00}")], material);
    }

    /// <summary>A qué estado físico se puede pasar un tag a mano.</summary>
    public static TagCondition ConditionFor(ReusableTagStatus status) => status switch
    {
        ReusableTagStatus.Available => TagCondition.Ok,
        ReusableTagStatus.Damaged => TagCondition.Damaged,
        ReusableTagStatus.Lost => TagCondition.Lost,
        ReusableTagStatus.Retired => TagCondition.Retired,
        _ => throw new InvalidOperationException("Las asignaciones se realizan desde el módulo de operación correspondiente.")
    };

    public static ReusableTagStatus StatusFor(TagCondition condition, bool inUse) =>
        inUse ? ReusableTagStatus.InUse : condition switch
        {
            TagCondition.Ok => ReusableTagStatus.Available,
            TagCondition.Damaged => ReusableTagStatus.Damaged,
            TagCondition.Lost => ReusableTagStatus.Lost,
            _ => ReusableTagStatus.Retired
        };

    public static TagKind ToDomain(ReusableTagKind kind) => kind == ReusableTagKind.Wristband ? TagKind.Wristband : TagKind.Luggage;
    public static ReusableTagKind ToView(TagKind kind) => kind == TagKind.Wristband ? ReusableTagKind.Wristband : ReusableTagKind.Luggage;

    // ──────────────────────────── placas ────────────────────────────

    public static FixedPlateRow NormalizePlate(FixedPlateRow draft)
    {
        var clean = draft with
        {
            Code = NormalizeCode(draft.Code),
            Location = InputSanitizer.Text(draft.Location, 120)?.Trim() ?? "",
            Target = draft.Target.Trim()
        };

        ValidateCode(clean.Code);

        if (clean.Location.Length == 0 || !HardwareLabels.PlateActions.Contains(clean.Action))
            throw new InvalidOperationException("Completa ubicación y acción de la placa.");

        if (!IsSafeTarget(clean.Target))
            throw new InvalidOperationException("Usa una ruta local que empiece con / o una URL HTTPS válida, sin credenciales.");

        return clean;
    }

    /// <summary>Ruta local que no salte de dominio (<c>//</c>) o URL HTTPS sin credenciales.</summary>
    public static bool IsSafeTarget(string target) =>
        !string.IsNullOrWhiteSpace(target)
        && !target.Any(char.IsControl)
        && !target.Contains('\\')
        && ((target.StartsWith('/') && !target.StartsWith("//"))
            || (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme == "https" && string.IsNullOrEmpty(uri.UserInfo)));

    public static readonly IReadOnlyDictionary<string, PlateAction> Actions = new Dictionary<string, PlateAction>
    {
        ["Carta Digital"] = PlateAction.DigitalMenu,
        ["Concierge & Wi-Fi"] = PlateAction.Concierge,
        ["Agenda del Resort"] = PlateAction.ResortAgenda
    };

    public static string Label(PlateAction action) => Actions.First(x => x.Value == action).Key;

    public static PlateLocation ToDomain(PlateDestination destination) => destination switch
    {
        PlateDestination.Accommodation => PlateLocation.Accommodation,
        PlateDestination.Restaurant => PlateLocation.Restaurant,
        _ => PlateLocation.CommonArea
    };

    public static PlateDestination ToView(PlateLocation location) => location switch
    {
        PlateLocation.Accommodation => PlateDestination.Accommodation,
        PlateLocation.Restaurant => PlateDestination.Restaurant,
        _ => PlateDestination.CommonArea
    };

    public static DeviceKind ToDomain(PeripheralKind kind) => kind switch
    {
        PeripheralKind.NfcReader => DeviceKind.NfcReader,
        PeripheralKind.Printer58 => DeviceKind.Printer58,
        PeripheralKind.Printer80 => DeviceKind.Printer80,
        _ => DeviceKind.QrScanner
    };

    public static PeripheralKind ToView(DeviceKind kind) => kind switch
    {
        DeviceKind.NfcReader => PeripheralKind.NfcReader,
        DeviceKind.Printer58 => PeripheralKind.Printer58,
        DeviceKind.Printer80 => PeripheralKind.Printer80,
        _ => PeripheralKind.QrScanner
    };

    public static DeviceConnection ToDomain(PeripheralConnection connection) => connection switch
    {
        PeripheralConnection.Network => DeviceConnection.Network,
        PeripheralConnection.Browser => DeviceConnection.Browser,
        _ => DeviceConnection.Usb
    };

    public static PeripheralConnection ToView(DeviceConnection connection) => connection switch
    {
        DeviceConnection.Network => PeripheralConnection.Network,
        DeviceConnection.Browser => PeripheralConnection.Browser,
        _ => PeripheralConnection.Usb
    };

    [GeneratedRegex("^[A-Z][A-Z0-9-]{1,23}$")]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[A-Z][A-Z0-9-]{0,11}$")]
    private static partial Regex PrefixPattern();

    [GeneratedRegex("^(?:[0-9A-F]{2}:){3,9}[0-9A-F]{2}$")]
    private static partial Regex UidPattern();
}
