using System.Security;
using System.Text;

namespace AuraStay.Web.Features.Devices.Registry.Models;

public sealed record HardwareQrMatrix(int Size, IReadOnlyList<(int X, int Y)> Cells);

/// <summary>QR nativo en modo byte, versiones 1 a 5, nivel L y máscara 0. Incluye cuatro módulos de zona silenciosa.</summary>
public static class HardwareQr
{
    public static HardwareQrMatrix Encode(string payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload);
        int[] capacities = [19, 34, 55, 80, 108];
        int[] eccLengths = [7, 10, 15, 20, 26];
        var versionIndex = Array.FindIndex(capacities, capacity => bytes.Length <= capacity - 2);
        if (versionIndex < 0) throw new ArgumentException("El destino supera los 106 bytes. Usa un enlace más corto para el QR.");
        var capacity = capacities[versionIndex]; var eccLength = eccLengths[versionIndex]; var side = 21 + versionIndex * 4;
        var bits = new List<bool>();
        void Append(int value, int count) { for (var i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
        Append(4, 4); Append(bytes.Length, 8); foreach (var value in bytes) Append(value, 8);
        Append(0, Math.Min(4, capacity * 8 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false);
        var data = new List<byte>();
        for (var i = 0; i < bits.Count; i += 8) { var value = 0; for (var j = 0; j < 8; j++) value = value * 2 + (bits[i + j] ? 1 : 0); data.Add((byte)value); }
        for (var pad = 0; data.Count < capacity; pad++) data.Add((byte)(pad % 2 == 0 ? 0xec : 0x11));
        var divisor = new byte[eccLength]; divisor[^1] = 1; byte root = 1;
        for (var i = 0; i < eccLength; i++) { for (var j = 0; j < eccLength; j++) { divisor[j] = Multiply(divisor[j], root); if (j + 1 < eccLength) divisor[j] ^= divisor[j + 1]; } root = Multiply(root, 2); }
        var remainder = new byte[eccLength];
        foreach (var value in data) { var factor = (byte)(value ^ remainder[0]); Array.Copy(remainder, 1, remainder, 0, eccLength - 1); remainder[^1] = 0; for (var j = 0; j < eccLength; j++) remainder[j] ^= Multiply(divisor[j], factor); }
        data.AddRange(remainder);
        var matrix = new bool[side, side]; var reserved = new bool[side, side];
        void Set(int x, int y, bool dark) { matrix[x, y] = dark; reserved[x, y] = true; }
        for (var i = 0; i < side; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        void Finder(int cx, int cy) { for (var dy = -4; dy <= 4; dy++) for (var dx = -4; dx <= 4; dx++) { var x = cx + dx; var y = cy + dy; if (x < 0 || y < 0 || x >= side || y >= side) continue; var distance = Math.Max(Math.Abs(dx), Math.Abs(dy)); Set(x, y, distance != 2 && distance != 4); } }
        Finder(3, 3); Finder(side - 4, 3); Finder(3, side - 4);
        if (versionIndex > 0) { var center = side - 7; for (var y = -2; y <= 2; y++) for (var x = -2; x <= 2; x++) Set(center + x, center + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1); }
        const int format = 0x77c4;
        bool FormatBit(int index) => ((format >> index) & 1) != 0;
        for (var i = 0; i <= 5; i++) Set(8, i, FormatBit(i));
        Set(8, 7, FormatBit(6)); Set(8, 8, FormatBit(7)); Set(7, 8, FormatBit(8));
        for (var i = 9; i < 15; i++) Set(14 - i, 8, FormatBit(i));
        for (var i = 0; i < 8; i++) Set(side - 1 - i, 8, FormatBit(i));
        for (var i = 8; i < 15; i++) Set(8, side - 15 + i, FormatBit(i));
        Set(8, side - 8, true);
        var bitIndex = 0;
        for (var right = side - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var vertical = 0; vertical < side; vertical++) for (var column = 0; column < 2; column++)
            {
                var x = right - column; var y = ((right + 1) & 2) == 0 ? side - 1 - vertical : vertical;
                if (reserved[x, y]) continue;
                var dark = bitIndex < data.Count * 8 && ((data[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                matrix[x, y] = dark ^ ((x + y) % 2 == 0); bitIndex++;
            }
        }
        var cells = new List<(int X, int Y)>();
        for (var y = 0; y < side; y++) for (var x = 0; x < side; x++) if (matrix[x, y]) cells.Add((x + 4, y + 4));
        return new(side + 8, cells);
    }
    public static string Svg(HardwareExport item, bool circular)
    {
        var matrix = Encode(item.Payload); var code = SecurityElement.Escape(item.Code);
        var path = string.Concat(matrix.Cells.Select(cell => $"M{cell.X} {cell.Y}h1v1h-1z"));
        var shape = circular ? "<circle cx='50' cy='50' r='49' fill='white' stroke='black' stroke-width='.4'/><circle cx='50' cy='6' r='2' fill='white' stroke='black' stroke-width='.3'/>" : "<rect x='1' y='1' width='98' height='104' rx='5' fill='white' stroke='black' stroke-width='.4'/>";
        return $"<svg xmlns='http://www.w3.org/2000/svg' width='70mm' height='{(circular ? 70 : 75)}mm' viewBox='0 0 100 {(circular ? 100 : 107)}' role='img' aria-label='QR de {code}'><title>AuraStay · {code}</title>{shape}<text x='50' y='20' text-anchor='middle' font-family='serif' font-size='7' fill='black'>AuraStay</text><svg x='18' y='24' width='64' height='64' viewBox='0 0 {matrix.Size} {matrix.Size}' shape-rendering='crispEdges'><rect width='{matrix.Size}' height='{matrix.Size}' fill='white'/><path d='{path}' fill='black'/></svg><text x='50' y='94' text-anchor='middle' font-family='monospace' font-size='4' fill='black'>{code}</text></svg>";
    }
    private static byte Multiply(byte x, byte y) { var result = 0; for (var i = 7; i >= 0; i--) { result = (result << 1) ^ ((result >> 7) * 0x11d); result ^= ((y >> i) & 1) * x; } return (byte)result; }
}
