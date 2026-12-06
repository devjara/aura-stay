using System.Globalization;
using System.Security;
using System.Text;
using QRCoder;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>Dónde va a parar un QR: decide el color y qué logo lleva.</summary>
public enum QrMedium
{
    /// <summary>Pantalla o impresión a color: el color del negocio si contrasta.</summary>
    Screen,

    /// <summary>Impresora térmica: negro, y el logo a una tinta.</summary>
    Thermal,

    /// <summary>Grabado láser o 3D: como la térmica, a una tinta.</summary>
    Engraving
}

/// <summary>El hueco del logo, en módulos, dentro de <see cref="QrLayout"/>.</summary>
/// <param name="Plate">Esquina superior izquierda de la placa blanca, en módulos enteros.</param>
/// <param name="PlateSide">Lado de la placa: el logo más un módulo de margen por lado.</param>
public readonly record struct QrLogoBox(int Plate, int PlateSide)
{
    /// <summary>Donde se dibuja el logo, dentro de la placa.</summary>
    public int Image => Plate + 1;

    public int ImageSide => PlateSide - 2;

    public bool Contains(int x, int y) =>
        x >= Plate && x < Plate + PlateSide && y >= Plate && y < Plate + PlateSide;
}

/// <summary>
/// Un QR ya resuelto: qué módulos van oscuros, contando la zona de silencio,
/// y dónde va el logo si lleva.
/// </summary>
/// <param name="Size">Lado total en módulos, zona de silencio incluida.</param>
/// <param name="Quiet">Ancho de la zona de silencio: 4 módulos.</param>
public sealed class QrLayout(int size, int quiet, int version, bool[,] dark, QrLogoBox? logo)
{
    public int Size { get; } = size;
    public int Quiet { get; } = quiet;
    public int Version { get; } = version;
    public QrLogoBox? Logo { get; } = logo;

    /// <summary>
    /// ¿Va oscuro este módulo? Bajo la placa del logo nunca: ahí se dibuja la
    /// placa blanca, y la corrección de errores recupera lo que falta.
    /// </summary>
    public bool IsDark(int x, int y) => dark[x, y] && Logo?.Contains(x, y) != true;
}

/// <summary>
/// La pieza única que arma los códigos QR del sistema con la marca del
/// negocio: la carta, las placas, las etiquetas y los tickets.
/// </summary>
/// <remarks>
/// <para>
/// <b>El código lo genera QRCoder.</b> Aquí solo se decide la corrección, la
/// versión, el hueco del logo y el color, y se dibuja en SVG.
/// </para>
/// <para>
/// <b>Lo que no se negocia es que escanee:</b>
/// </para>
/// <list type="bullet">
/// <item>Con logo, corrección H (recupera hasta el 30 %). El logo ocupa como
/// mucho el 20 % del lado, sobre una placa blanca con un módulo de margen. Con
/// el mínimo de versión que se fuerza, la placa tapa menos del 10 % del código
/// y nunca alcanza los tres cuadros de las esquinas.</item>
/// <item>Sin logo, corrección Q (25 %): un QR impreso se mancha y se raya.</item>
/// <item>Los módulos contrastan con el blanco al menos
/// <see cref="MinContrast"/>; un color de marca claro se oscurece, o vuelve al
/// negro.</item>
/// <item>Zona de silencio de cuatro módulos, siempre blanca.</item>
/// </list>
/// <para>
/// SVG y no PNG: se ve igual de nítido en pantalla, en térmica y en una
/// imprenta, y el logo va dentro sin una biblioteca de imágenes en el
/// servidor.
/// </para>
/// </remarks>
public static class BrandQr
{
    /// <summary>
    /// 7:1 contra el blanco. Más estricto que el 4.5 de la letra: un lector
    /// de QR con poca luz necesita más diferencia que un ojo.
    /// </summary>
    public const double MinContrast = 7.0;

    /// <summary>El logo, como mucho, el 20 % del lado del código.</summary>
    public const double MaxLogoShare = 0.20;

    /// <summary>
    /// Con logo, al menos versión 4 (33 módulos): con menos, la placa queda
    /// demasiado cerca de los cuadros de posición.
    /// </summary>
    public const int MinLogoVersion = 4;

    /// <summary>
    /// Resuelve el QR: corrección, versión y hueco del logo.
    /// </summary>
    /// <exception cref="ArgumentException">Vacío o más largo de lo que cabe en un QR.</exception>
    public static QrLayout Layout(string payload, bool withLogo)
    {
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("No hay nada que poner en el QR.");

        var ecc = withLogo ? QRCodeGenerator.ECCLevel.H : QRCodeGenerator.ECCLevel.Q;
        using var generator = new QRCodeGenerator();
        QRCodeData data;

        try
        {
            data = generator.CreateQrCode(payload, ecc);

            if (withLogo && data.Version < MinLogoVersion)
            {
                data.Dispose();
                data = generator.CreateQrCode(payload, ecc, requestedVersion: MinLogoVersion);
            }
        }
        catch (Exception ex) when (ex is not ArgumentException)
        {
            throw new ArgumentException("El contenido es demasiado largo para un QR. Usa un enlace más corto.", ex);
        }

        using (data)
        {
            var size = data.ModuleMatrix.Count;
            var side = 21 + 4 * (data.Version - 1);
            var quiet = (size - side) / 2;
            var dark = new bool[size, size];

            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
                dark[x, y] = data.ModuleMatrix[y][x];

            return new QrLayout(size, quiet, data.Version, dark, withLogo ? LogoBox(side, quiet) : null);
        }
    }

    /// <summary>
    /// El hueco del logo: centrado, en módulos enteros, con el logo como mucho
    /// en el 20 % del lado y un módulo de margen alrededor.
    /// </summary>
    public static QrLogoBox LogoBox(int side, int quiet)
    {
        var image = (int)Math.Floor(side * MaxLogoShare);
        var plate = image + 2;

        // Que quede centrado sobre la rejilla: lo que sobra a cada lado, entero.
        if ((side - plate) % 2 != 0)
            plate--;

        return new QrLogoBox(quiet + (side - plate) / 2, plate);
    }

    /// <summary>
    /// El color de los módulos. El del negocio solo en pantalla, si se pidió y
    /// contrasta; oscurecido si no; en térmica y grabado, negro.
    /// </summary>
    public static string ModuleColor(string? brandColor, bool useBrandColor, QrMedium medium)
    {
        if (medium != QrMedium.Screen || !useBrandColor || brandColor is null)
            return "#000000";

        return BrandRules.ShadeWithContrast(brandColor, MinContrast);
    }

    /// <summary>
    /// El QR en SVG.
    /// </summary>
    /// <param name="logo">La imagen del centro, o <c>null</c> para un QR sin logo.</param>
    /// <param name="monochromeLogo">Pasar el logo a una tinta al pintarlo (térmica y grabado).</param>
    /// <param name="sizeMm">Tamaño físico, para el archivo que se descarga. Sin él, ocupa su contenedor.</param>
    public static string Svg(string payload, string moduleColor, BrandImage? logo, bool monochromeLogo,
        string ariaLabel, double? sizeMm = null)
    {
        if (!BrandRules.TryNormalizeColor(moduleColor, out var color) || color is null)
            throw new ArgumentException("El color de los módulos no es válido.", nameof(moduleColor));

        var layout = Layout(payload, logo is not null);
        var size = layout.Size.ToString(CultureInfo.InvariantCulture);
        var physical = sizeMm is { } mm
            ? $" width='{mm.ToString(CultureInfo.InvariantCulture)}mm' height='{mm.ToString(CultureInfo.InvariantCulture)}mm'"
            : "";

        var svg = new StringBuilder();
        svg.Append($"<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' viewBox='0 0 {size} {size}'{physical} ")
            .Append($"shape-rendering='crispEdges' role='img' aria-label='{SecurityElement.Escape(ariaLabel)}'>")
            .Append($"<rect width='{size}' height='{size}' fill='#FFFFFF'/>")
            .Append($"<path fill='{color}' d='{Path(layout)}'/>");

        if (logo is not null && layout.Logo is { } box)
        {
            var href = $"data:{logo.ContentType};base64,{Convert.ToBase64String(logo.Content)}";

            if (monochromeLogo)
                svg.Append(MonochromeFilter);

            svg.Append($"<rect x='{box.Plate}' y='{box.Plate}' width='{box.PlateSide}' height='{box.PlateSide}' fill='#FFFFFF'/>")
                .Append($"<image x='{box.Image}' y='{box.Image}' width='{box.ImageSide}' height='{box.ImageSide}' ")
                .Append("preserveAspectRatio='xMidYMid meet' ")
                .Append(monochromeLogo ? $"filter='url(#{MonochromeFilterId})' " : "")
                .Append($"href='{href}' xlink:href='{href}'/>");
        }

        return svg.Append("</svg>").ToString();
    }

    /// <summary>El SVG como <c>data:</c>, para un <c>&lt;img&gt;</c> o un enlace de descarga.</summary>
    public static string DataUri(string svg) =>
        "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

    public const string MonochromeFilterId = "aurastay-qr-mono";

    /// <summary>
    /// A gris y luego a blanco o negro, transparencia incluida: lo que imprime
    /// una térmica. El mismo id en todos los QR de una página no estorba,
    /// porque el filtro es idéntico.
    /// </summary>
    private const string MonochromeFilter =
        "<defs><filter id='" + MonochromeFilterId + "' color-interpolation-filters='sRGB'>" +
        "<feColorMatrix type='matrix' values='0.2126 0.7152 0.0722 0 0 0.2126 0.7152 0.0722 0 0 0.2126 0.7152 0.0722 0 0 0 0 0 1 0'/>" +
        "<feComponentTransfer><feFuncR type='discrete' tableValues='0 1'/><feFuncG type='discrete' tableValues='0 1'/>" +
        "<feFuncB type='discrete' tableValues='0 1'/><feFuncA type='discrete' tableValues='0 1'/></feComponentTransfer>" +
        "</filter></defs>";

    /// <summary>Los módulos oscuros, juntando los que van seguidos en una fila.</summary>
    private static string Path(QrLayout layout)
    {
        var d = new StringBuilder();

        for (var y = 0; y < layout.Size; y++)
        {
            var x = 0;

            while (x < layout.Size)
            {
                if (!layout.IsDark(x, y))
                {
                    x++;
                    continue;
                }

                var start = x;

                while (x < layout.Size && layout.IsDark(x, y))
                    x++;

                d.Append($"M{start} {y}h{x - start}v1h-{x - start}z");
            }
        }

        return d.ToString();
    }
}
