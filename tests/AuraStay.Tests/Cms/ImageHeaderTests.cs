using System.Buffers.Binary;
using System.Text;
using AuraStay.Web.Features.Cms.Media.Services;
using Xunit;

namespace AuraStay.Tests.Cms;

/// <summary>
/// Formato y dimensiones de una imagen leídos de su cabecera, con los bytes
/// mínimos de cada formato.
/// </summary>
public sealed class ImageHeaderTests
{
    /// <summary>
    /// Cada formato admitido da su tipo y sus medidas, incluidas las tres
    /// variantes de WebP y un JPEG con un segmento antes del marco.
    /// </summary>
    [Theory]
    [InlineData("png", "image/png", 1600, 900)]
    [InlineData("jpeg", "image/jpeg", 1200, 800)]
    [InlineData("webp-lossy", "image/webp", 640, 480)]
    [InlineData("webp-lossless", "image/webp", 300, 200)]
    [InlineData("webp-extended", "image/webp", 4000, 3000)]
    public void Supported_formats_report_their_type_and_size(string format, string type, int width, int height)
    {
        var info = ImageHeader.Read(Sample(format, width, height));

        Assert.Equal(new ImageInfo(type, width, height), info);
    }

    /// <summary>
    /// Un SVG, un archivo cortado o una cabecera con medidas en cero no son imágenes válidas.
    /// </summary>
    [Fact]
    public void Svg_truncated_files_and_empty_sizes_are_rejected()
    {
        Assert.Null(ImageHeader.Read(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"/>")));
        Assert.Null(ImageHeader.Read(Sample("png", 10, 10)[..20]));
        Assert.Null(ImageHeader.Read(Sample("jpeg", 10, 10)[..12]));
        Assert.Null(ImageHeader.Read(Sample("png", 0, 10)));
    }

    /// <summary>Los bytes mínimos de cada formato con las medidas pedidas.</summary>
    public static byte[] Sample(string format, int width, int height)
    {
        switch (format)
        {
            case "png":
            {
                var b = new byte[33];
                new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D }.CopyTo(b, 0);
                "IHDR"u8.CopyTo(b.AsSpan(12));
                BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(16), (uint)width);
                BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(20), (uint)height);
                return b;
            }
            case "jpeg":
            {
                var b = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x11, 0x08 };
                b.AddRange([(byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width]);
                b.AddRange(new byte[12]);
                return [.. b];
            }
            case "webp-lossy":
            {
                var b = Riff("VP8 ");
                b[23] = 0x9D; b[24] = 0x01; b[25] = 0x2A;
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(26), (ushort)width);
                BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(28), (ushort)height);
                return b;
            }
            case "webp-lossless":
            {
                var b = Riff("VP8L");
                b[20] = 0x2F;
                BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(21), (uint)(width - 1) | (uint)(height - 1) << 14);
                return b;
            }
            case "webp-extended":
            {
                var b = Riff("VP8X");
                var (w, h) = (width - 1, height - 1);
                b[24] = (byte)w; b[25] = (byte)(w >> 8); b[26] = (byte)(w >> 16);
                b[27] = (byte)h; b[28] = (byte)(h >> 8); b[29] = (byte)(h >> 16);
                return b;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(format));
        }
    }

    private static byte[] Riff(string chunk)
    {
        var b = new byte[32];
        "RIFF"u8.CopyTo(b);
        "WEBP"u8.CopyTo(b.AsSpan(8));
        Encoding.ASCII.GetBytes(chunk).CopyTo(b, 12);
        return b;
    }
}
