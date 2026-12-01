using System.Text;

namespace AuraStay.Web.Features.Luggage.LostProperty.Models;

/// <summary>QR versión 1-L en modo byte, máscara 0 y corrección Reed–Solomon. Codifica el folio, con zona silenciosa de cuatro módulos.</summary>
public static class PropertyQr
{
    public static IReadOnlyList<(int X, int Y)> Cells(string code)
    {
        var bytes = Encoding.UTF8.GetBytes(code);
        if (bytes.Length > 17) throw new ArgumentException("El folio supera la capacidad de la etiqueta QR.", nameof(code));
        var bits = new List<bool>();
        void Append(int value, int length) { for (var i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0); }
        Append(4, 4); Append(bytes.Length, 8); foreach (var b in bytes) Append(b, 8);
        Append(0, Math.Min(4, 152 - bits.Count)); while (bits.Count % 8 != 0) bits.Add(false);
        var data = new List<byte>();
        for (var i = 0; i < bits.Count; i += 8) { var value = 0; for (var j = 0; j < 8; j++) value = value * 2 + (bits[i + j] ? 1 : 0); data.Add((byte)value); }
        for (var pad = 0; data.Count < 19; pad++) data.Add((byte)(pad % 2 == 0 ? 0xec : 0x11));
        var divisor = new byte[7]; divisor[6] = 1; byte root = 1;
        for (var i = 0; i < 7; i++) { for (var j = 0; j < 7; j++) { divisor[j] = Multiply(divisor[j], root); if (j + 1 < 7) divisor[j] ^= divisor[j + 1]; } root = Multiply(root, 2); }
        var remainder = new byte[7];
        foreach (var b in data) { var factor = (byte)(b ^ remainder[0]); Array.Copy(remainder, 1, remainder, 0, 6); remainder[6] = 0; for (var j = 0; j < 7; j++) remainder[j] ^= Multiply(divisor[j], factor); }
        data.AddRange(remainder);
        var matrix = new bool[21, 21]; var reserved = new bool[21, 21];
        void Set(int x, int y, bool dark) { matrix[x, y] = dark; reserved[x, y] = true; }
        for (var i = 0; i < 21; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
        void Finder(int cx, int cy) { for (var dy = -4; dy <= 4; dy++) for (var dx = -4; dx <= 4; dx++) { var x = cx + dx; var y = cy + dy; if (x < 0 || y < 0 || x >= 21 || y >= 21) continue; var distance = Math.Max(Math.Abs(dx), Math.Abs(dy)); Set(x, y, distance != 2 && distance != 4); } }
        Finder(3, 3); Finder(17, 3); Finder(3, 17);
        const int format = 0x77c4;
        bool FormatBit(int index) => ((format >> index) & 1) != 0;
        for (var i = 0; i <= 5; i++) Set(8, i, FormatBit(i));
        Set(8, 7, FormatBit(6)); Set(8, 8, FormatBit(7)); Set(7, 8, FormatBit(8));
        for (var i = 9; i < 15; i++) Set(14 - i, 8, FormatBit(i));
        for (var i = 0; i < 8; i++) Set(20 - i, 8, FormatBit(i));
        for (var i = 8; i < 15; i++) Set(8, 6 + i, FormatBit(i));
        Set(8, 13, true);
        var bitIndex = 0;
        for (var right = 20; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (var vertical = 0; vertical < 21; vertical++) for (var column = 0; column < 2; column++)
            {
                var x = right - column; var y = ((right + 1) & 2) == 0 ? 20 - vertical : vertical;
                if (reserved[x, y]) continue;
                var dark = bitIndex < data.Count * 8 && ((data[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                matrix[x, y] = dark ^ ((x + y) % 2 == 0); bitIndex++;
            }
        }
        var cells = new List<(int X, int Y)>();
        for (var y = 0; y < 21; y++) for (var x = 0; x < 21; x++) if (matrix[x, y]) cells.Add((x + 4, y + 4));
        return cells;
    }
    private static byte Multiply(byte x, byte y)
    {
        var result = 0;
        for (var i = 7; i >= 0; i--) { result = (result << 1) ^ ((result >> 7) * 0x11d); result ^= ((y >> i) & 1) * x; }
        return (byte)result;
    }
}
