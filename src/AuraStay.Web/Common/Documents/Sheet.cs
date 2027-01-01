using System.Globalization;

namespace AuraStay.Web.Common.Documents;

/// <summary>Un color, cada parte de 0 a 255.</summary>
public readonly record struct SheetColor(byte Red, byte Green, byte Blue)
{
    public static readonly SheetColor White = new(255, 255, 255);

    /// <summary>De <c>#RRGGBB</c>.</summary>
    public static SheetColor Parse(string hex) => new(Part(hex, 1), Part(hex, 3), Part(hex, 5));

    /// <summary>El mismo color sobre papel blanco: 1 es entero y 0 es blanco.</summary>
    public SheetColor Tint(double share) => new(Mix(Red, share), Mix(Green, share), Mix(Blue, share));

    private static byte Part(string hex, int at) => byte.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static byte Mix(byte part, double share) => (byte)Math.Round(part * share + 255 * (1 - share));
}

public enum SheetAlign { Left, Center, Right }

/// <summary>Una pieza dibujada en la hoja.</summary>
public abstract record SheetItem;

/// <summary>Una línea de texto. <paramref name="X"/> es donde empieza, su centro o donde termina, según <paramref name="Align"/>.</summary>
public sealed record SheetText(double X, double Y, string Text, double Size, SheetColor Color, bool Bold, SheetAlign Align) : SheetItem;

/// <summary>Una forma, con fondo, con borde o con los dos.</summary>
public sealed record SheetShape(SheetPath Path, SheetColor? Fill, SheetColor? Border, bool Dashed) : SheetItem;

public sealed record SheetPicture(double X, double Y, double Width, double Height, SheetJpeg Image) : SheetItem;

/// <summary>Una hoja tamaño carta. Las medidas van en puntos y se cuentan desde arriba.</summary>
public sealed class SheetPage
{
    private readonly List<SheetItem> _items = [];

    public IReadOnlyList<SheetItem> Items => _items;

    public void Text(double x, double y, string text, double size, SheetColor color, bool bold = false, SheetAlign align = SheetAlign.Left) =>
        _items.Add(new SheetText(x, y, Helvetica.Printable(text), size, color, bold, align));

    public void Shape(SheetPath path, SheetColor? fill, SheetColor? border = null, bool dashed = false) => _items.Add(new SheetShape(path, fill, border, dashed));

    /// <summary>La imagen completa y centrada en ese espacio, sin estirarla.</summary>
    public void Picture(double x, double y, double width, double height, SheetJpeg image)
    {
        var scale = Math.Min(width / image.Width, height / image.Height);
        var (wide, tall) = (image.Width * scale, image.Height * scale);
        _items.Add(new SheetPicture(x + (width - wide) / 2, y + (height - tall) / 2, wide, tall, image));
    }
}

/// <summary>Un documento dibujado una sola vez: <see cref="PdfWriter"/> lo descarga y <see cref="SvgWriter"/> lo enseña.</summary>
public sealed class Sheet
{
    public const double Width = 612;
    public const double Height = 792;

    private readonly List<SheetPage> _pages = [new()];

    public IReadOnlyList<SheetPage> Pages => _pages;

    public SheetPage Last => _pages[^1];

    public void AddPage() => _pages.Add(new SheetPage());
}
