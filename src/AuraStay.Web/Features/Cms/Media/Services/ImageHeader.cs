using System.Buffers.Binary;

namespace AuraStay.Web.Features.Cms.Media.Services;

/// <summary>El formato y las dimensiones de una imagen, leídos de su cabecera.</summary>
public sealed record ImageInfo(string ContentType, int Width, int Height);

/// <summary>
/// Lee el ancho y el alto de un PNG, JPEG o WebP sin decodificar la imagen.
/// Cualquier otra cosa, o una cabecera rota, da <c>null</c>.
/// </summary>
public static class ImageHeader
{
    public static ImageInfo? Read(ReadOnlySpan<byte> bytes)
    {
        var size = Png(bytes) ?? Jpeg(bytes) ?? WebP(bytes);
        if (size is not { } found || found.Width <= 0 || found.Height <= 0) return null;
        return new ImageInfo(found.Type, found.Width, found.Height);
    }

    private static (string Type, int Width, int Height)? Png(ReadOnlySpan<byte> b)
    {
        if (b.Length < 24 || !b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) || !b[12..16].SequenceEqual("IHDR"u8))
            return null;
        return ("image/png", (int)BinaryPrimitives.ReadUInt32BigEndian(b[16..20]), (int)BinaryPrimitives.ReadUInt32BigEndian(b[20..24]));
    }

    private static (string Type, int Width, int Height)? Jpeg(ReadOnlySpan<byte> b)
    {
        if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return null;

        var i = 2;
        while (i + 3 < b.Length)
        {
            if (b[i] != 0xFF) return null;
            var marker = b[i + 1];
            if (marker == 0xFF) { i++; continue; }
            if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7)) { i += 2; continue; }
            if (marker is 0xD9 or 0xDA) return null;

            var length = BinaryPrimitives.ReadUInt16BigEndian(b[(i + 2)..(i + 4)]);
            if (length < 2) return null;
            var isFrame = marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);
            if (isFrame)
            {
                if (i + 9 > b.Length) return null;
                return ("image/jpeg", BinaryPrimitives.ReadUInt16BigEndian(b[(i + 7)..(i + 9)]), BinaryPrimitives.ReadUInt16BigEndian(b[(i + 5)..(i + 7)]));
            }
            i += 2 + length;
        }
        return null;
    }

    private static (string Type, int Width, int Height)? WebP(ReadOnlySpan<byte> b)
    {
        if (b.Length < 30 || !b[..4].SequenceEqual("RIFF"u8) || !b[8..12].SequenceEqual("WEBP"u8)) return null;
        var chunk = b[12..16];

        if (chunk.SequenceEqual("VP8 "u8))
        {
            if (b[23] != 0x9D || b[24] != 0x01 || b[25] != 0x2A) return null;
            return ("image/webp", BinaryPrimitives.ReadUInt16LittleEndian(b[26..28]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(b[28..30]) & 0x3FFF);
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            if (b[20] != 0x2F) return null;
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(b[21..25]);
            return ("image/webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8X"u8))
            return ("image/webp", (b[24] | b[25] << 8 | b[26] << 16) + 1, (b[27] | b[28] << 8 | b[29] << 16) + 1);

        return null;
    }
}
