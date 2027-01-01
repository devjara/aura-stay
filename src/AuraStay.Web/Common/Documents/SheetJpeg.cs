namespace AuraStay.Web.Common.Documents;

/// <summary>Una imagen JPEG: sus bytes para el PDF y su dirección para la pantalla.</summary>
public sealed record SheetJpeg(byte[] Content, int Width, int Height, bool IsGray, string Url)
{
    /// <summary><c>null</c> si no es un JPEG en gris o en color que un PDF pueda llevar tal cual.</summary>
    public static SheetJpeg? Read(byte[] content, string url)
    {
        if (content.Length < 4 || content[0] != 0xFF || content[1] != 0xD8)
            return null;

        for (var at = 2; at + 9 < content.Length && content[at] == 0xFF;)
        {
            var mark = content[at + 1];
            if (mark == 0xFF)
            {
                at++;
                continue;
            }
            if (mark is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                var (height, width, colors) = (Number(content, at + 5), Number(content, at + 7), content[at + 9]);
                return width > 0 && height > 0 && colors is 1 or 3 ? new SheetJpeg(content, width, height, colors == 1, url) : null;
            }
            at += 2 + Number(content, at + 2);
        }
        return null;
    }

    private static int Number(byte[] content, int at) => content[at] << 8 | content[at + 1];
}
