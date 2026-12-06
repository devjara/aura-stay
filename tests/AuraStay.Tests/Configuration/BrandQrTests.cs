using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Devices.Registry.Models;
using Xunit;
using ZXing;
using ZXing.Common;

namespace AuraStay.Tests.Configuration;

/// <summary>
/// La pieza única de los QR. Lo que no se negocia es que escanee, así que
/// cada QR se vuelve a leer con un decodificador de verdad (ZXing.Net, solo en
/// las pruebas) y tiene que dar lo mismo que se le puso.
/// </summary>
/// <remarks>
/// El SVG no se puede rasterizar aquí sin una biblioteca de imágenes, así que
/// se rasteriza la disposición (<see cref="QrLayout"/>) y aparte se comprueba
/// que el SVG dibuja exactamente esos módulos. Las dos mitades juntas dicen
/// que el SVG escanea.
/// </remarks>
public sealed class BrandQrTests
{
    private const string MenuUrl = "https://reservas.ejemplo.mx/menu/b1a5a000-0000-4000-8000-000000000001";

    private static readonly BrandImage Logo = new("image/png", BrandRulesTests.Png);

    /// <summary>
    /// Sin logo, un folio y una dirección se leen tal cual, y la corrección es
    /// Q: un QR impreso se mancha y se raya.
    /// </summary>
    [Theory]
    [InlineData("EQ-0042")]
    [InlineData("OP-0112")]
    [InlineData(MenuUrl)]
    public void A_plain_code_reads_back_its_payload(string payload)
    {
        var result = Decode(BrandQr.Layout(payload, withLogo: false), "#000000", hostileLogo: false);

        Assert.Equal(payload, result.Text);
        Assert.Equal("Q", result.ResultMetadata[ResultMetadataType.ERROR_CORRECTION_LEVEL]);
    }

    /// <summary>
    /// Con logo, el hueco del centro se llena de ruido —lo peor que puede
    /// llevar un logo— y el código se sigue leyendo, con corrección H.
    /// </summary>
    /// <remarks>
    /// Un folio corto forzaría una versión 1 o 2; con logo se sube al menos a
    /// la 4 para que la placa no se acerque a los cuadros de las esquinas. La
    /// dirección larga prueba una versión alta.
    /// </remarks>
    [Theory]
    [InlineData("EQ-0042")]
    [InlineData(MenuUrl)]
    [InlineData("https://reservas.ejemplo.mx/guest/una-propiedad-con-nombre-largo/cabana-del-bosque-numero-doce?origen=placa")]
    public void A_code_with_a_logo_reads_back_even_with_noise_in_the_center(string payload)
    {
        var layout = BrandQr.Layout(payload, withLogo: true);

        Assert.True(layout.Version >= BrandQr.MinLogoVersion);

        var result = Decode(layout, "#000000", hostileLogo: true);

        Assert.Equal(payload, result.Text);
        Assert.Equal("H", result.ResultMetadata[ResultMetadataType.ERROR_CORRECTION_LEVEL]);
    }

    /// <summary>
    /// En el color del negocio también se lee: el teal de AuraStay y un
    /// amarillo que hubo que oscurecer.
    /// </summary>
    [Theory]
    [InlineData("#0F766E")]
    [InlineData("#FFD400")]
    public void A_code_in_the_brand_color_reads_back(string brand)
    {
        var color = BrandQr.ModuleColor(brand, useBrandColor: true, QrMedium.Screen);
        var result = Decode(BrandQr.Layout(MenuUrl, withLogo: true), color, hostileLogo: true);

        Assert.Equal(MenuUrl, result.Text);
    }

    /// <summary>
    /// El logo, como mucho el 20 % del lado, centrado, con su margen, sin
    /// tocar la zona de silencio ni los cuadros de las esquinas. La placa tapa
    /// menos del 10 % del código, lejos del 30 % que recupera la corrección H.
    /// </summary>
    [Theory]
    [InlineData("EQ-0042")]
    [InlineData(MenuUrl)]
    public void The_logo_box_stays_small_centered_and_off_the_finders(string payload)
    {
        var layout = BrandQr.Layout(payload, withLogo: true);
        var box = layout.Logo!.Value;
        var side = layout.Size - 2 * layout.Quiet;

        Assert.Equal(4, layout.Quiet);
        Assert.True(box.ImageSide <= side * BrandQr.MaxLogoShare);
        Assert.Equal(box.ImageSide + 2, box.PlateSide);
        Assert.Equal(layout.Size - box.Plate - box.PlateSide, box.Plate);
        Assert.True((double)(box.PlateSide * box.PlateSide) / (side * side) < 0.10);

        // Los cuadros de posición ocupan 7 × 7 más un módulo de separación.
        var finderEnd = layout.Quiet + 8;
        var finderStart = layout.Size - layout.Quiet - 8;
        Assert.True(box.Plate > finderEnd);
        Assert.True(box.Plate + box.PlateSide < finderStart);

        for (var i = 0; i < layout.Size; i++)
        {
            Assert.False(layout.IsDark(i, 0));
            Assert.False(layout.IsDark(0, i));
        }
    }

    /// <summary>
    /// El color de la marca solo si contrasta 7:1 con el blanco; un color
    /// claro se oscurece. En térmica y grabado, o si el negocio no lo quiere,
    /// negro.
    /// </summary>
    [Fact]
    public void The_module_color_keeps_contrast_and_goes_black_off_screen()
    {
        var yellow = BrandQr.ModuleColor("#FFD400", true, QrMedium.Screen);
        Assert.NotEqual("#FFD400", yellow);
        Assert.True(BrandRules.ContrastWithWhite(yellow) >= BrandQr.MinContrast);

        Assert.Equal("#1F2937", BrandQr.ModuleColor("#1F2937", true, QrMedium.Screen));
        Assert.Equal("#000000", BrandQr.ModuleColor("#0F766E", true, QrMedium.Thermal));
        Assert.Equal("#000000", BrandQr.ModuleColor("#0F766E", true, QrMedium.Engraving));
        Assert.Equal("#000000", BrandQr.ModuleColor("#0F766E", false, QrMedium.Screen));
        Assert.Equal("#000000", BrandQr.ModuleColor(null, true, QrMedium.Screen));
    }

    /// <summary>
    /// El SVG dibuja exactamente los módulos de la disposición, ni uno más
    /// bajo la placa del logo, y el logo va dentro, sin enlaces de fuera.
    /// </summary>
    [Fact]
    public void The_svg_draws_exactly_the_layout_with_the_logo_inside()
    {
        var svg = BrandQr.Svg(MenuUrl, "#0F766E", Logo, monochromeLogo: false, "QR de la carta");
        var layout = BrandQr.Layout(MenuUrl, withLogo: true);
        var doc = XDocument.Parse(svg);
        XNamespace ns = "http://www.w3.org/2000/svg";

        var drawn = Modules(doc.Descendants(ns + "path").Single().Attribute("d")!.Value);
        var expected = new HashSet<(int, int)>();
        for (var y = 0; y < layout.Size; y++)
        for (var x = 0; x < layout.Size; x++)
            if (layout.IsDark(x, y))
                expected.Add((x, y));

        Assert.Equal(expected, drawn);
        Assert.Equal("#0F766E", doc.Descendants(ns + "path").Single().Attribute("fill")!.Value);

        var image = doc.Descendants(ns + "image").Single();
        Assert.StartsWith("data:image/png;base64,", image.Attribute("href")!.Value);
        Assert.Equal(layout.Logo!.Value.Image.ToString(CultureInfo.InvariantCulture), image.Attribute("x")!.Value);
        Assert.Null(image.Attribute("filter"));
        Assert.DoesNotContain(doc.Descendants(), e => e.Name.LocalName == "script");
        Assert.Equal("QR de la carta", doc.Root!.Attribute("aria-label")!.Value);
    }

    /// <summary>
    /// En térmica, el logo se pasa a una tinta con un filtro dentro del mismo
    /// SVG. Sin logo, ni imagen ni filtro.
    /// </summary>
    [Fact]
    public void The_thermal_logo_is_filtered_and_no_logo_means_no_image()
    {
        var thermal = XDocument.Parse(BrandQr.Svg("EQ-0042", "#000000", Logo, monochromeLogo: true, "QR"));
        XNamespace ns = "http://www.w3.org/2000/svg";

        Assert.Single(thermal.Descendants(ns + "filter"));
        Assert.Equal($"url(#{BrandQr.MonochromeFilterId})", thermal.Descendants(ns + "image").Single().Attribute("filter")!.Value);

        var plain = XDocument.Parse(BrandQr.Svg("EQ-0042", "#000000", null, monochromeLogo: true, "QR"));
        Assert.Empty(plain.Descendants(ns + "image"));
        Assert.Empty(plain.Descendants(ns + "filter"));
    }

    /// <summary>
    /// El texto que oye el lector de pantalla se escapa: no puede romper el
    /// SVG ni colar marcado.
    /// </summary>
    [Fact]
    public void The_label_is_escaped()
    {
        var doc = XDocument.Parse(BrandQr.Svg("EQ-0042", "#000000", null, false, "Folio <b>'1'</b> & más"));

        Assert.Equal("Folio <b>'1'</b> & más", doc.Root!.Attribute("aria-label")!.Value);
        Assert.DoesNotContain(doc.Root.Descendants(), e => e.Name.LocalName == "b");
    }

    /// <summary>
    /// Vacío o demasiado largo no llega a dibujarse, y el aviso sale en
    /// castellano y sin el nombre del parámetro pegado.
    /// </summary>
    [Fact]
    public void Empty_and_oversized_payloads_are_refused_in_spanish()
    {
        var tooLong = Assert.Throws<ArgumentException>(() => BrandQr.Layout(new string('A', 3000), withLogo: true));
        Assert.Equal("El contenido es demasiado largo para un QR. Usa un enlace más corto.", tooLong.Message);

        Assert.Equal("No hay nada que poner en el QR.", Assert.Throws<ArgumentException>(() => BrandQr.Layout("", false)).Message);

        Assert.Null(BrandQrService.Check(MenuUrl));
        Assert.NotNull(BrandQrService.Check(new string('A', 3000)));
    }

    /// <summary>
    /// El arte de grabado envuelve el QR que llega, con el nombre del negocio
    /// arriba (escapado) y el folio abajo.
    /// </summary>
    [Fact]
    public void The_engraving_artwork_wraps_the_branded_qr()
    {
        var item = new HardwareExport("PLC-SUIT-01", "https://aurastay.example/guest/suite-aura");
        var qr = BrandQr.Svg(item.Payload, "#000000", Logo, monochromeLogo: true, "QR");
        var doc = XDocument.Parse(HardwareQr.Svg(item, circular: false, qr, "Cabañas & Lago"));
        XNamespace ns = "http://www.w3.org/2000/svg";

        var texts = doc.Descendants(ns + "text").Select(t => t.Value).ToList();
        Assert.Equal("Cabañas & Lago", texts.First());
        Assert.Equal("PLC-SUIT-01", texts.Last());

        var nested = doc.Root!.Elements(ns + "svg").Single();
        Assert.Equal("64", nested.Attribute("width")!.Value);
        Assert.Single(nested.Descendants(ns + "image"));
        Assert.Throws<ArgumentException>(() => HardwareQr.Svg(item, false, "<g/>", "x"));
    }

    // ──────────────────────────── apoyo ────────────────────────────

    /// <summary>
    /// Pinta la disposición a 4 píxeles por módulo y la lee con ZXing. Con
    /// <paramref name="hostileLogo"/>, el hueco del logo se llena de ruido
    /// fijo: los módulos que caen ahí salen al azar, como bajo un logo real.
    /// </summary>
    private static Result Decode(QrLayout layout, string color, bool hostileLogo)
    {
        const int scale = 4;
        var width = layout.Size * scale;
        var rgb = new byte[width * width * 3];
        var dark = (Hex(color, 1), Hex(color, 3), Hex(color, 5));
        var noise = new Random(1234);

        void Paint(int px, int py, (byte R, byte G, byte B) c)
        {
            var i = (py * width + px) * 3;
            (rgb[i], rgb[i + 1], rgb[i + 2]) = c;
        }

        for (var y = 0; y < layout.Size; y++)
        for (var x = 0; x < layout.Size; x++)
        {
            var inImage = hostileLogo && layout.Logo is { } box &&
                          x >= box.Image && x < box.Image + box.ImageSide &&
                          y >= box.Image && y < box.Image + box.ImageSide;

            for (var dy = 0; dy < scale; dy++)
            for (var dx = 0; dx < scale; dx++)
            {
                var on = inImage ? noise.Next(2) == 0 : layout.IsDark(x, y);
                Paint(x * scale + dx, y * scale + dy, on ? dark : ((byte)255, (byte)255, (byte)255));
            }
        }

        var reader = new BarcodeReaderGeneric
        {
            Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true }
        };

        var result = reader.Decode(new RGBLuminanceSource(rgb, width, width, RGBLuminanceSource.BitmapFormat.RGB24));

        Assert.NotNull(result);
        return result;
    }

    private static byte Hex(string color, int at) => byte.Parse(color.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    /// <summary>Los módulos que dibuja un trazo hecho de «M{x} {y}h{n}v1h-{n}z».</summary>
    private static HashSet<(int, int)> Modules(string d)
    {
        var modules = new HashSet<(int, int)>();

        foreach (Match m in Regex.Matches(d, @"M(\d+) (\d+)h(\d+)v1h-\3z"))
        {
            var x = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            var y = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            var run = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);

            for (var i = 0; i < run; i++)
                modules.Add((x + i, y));
        }

        Assert.Equal(d.Length, Regex.Matches(d, @"M(\d+) (\d+)h(\d+)v1h-\3z").Sum(m => m.Length));
        return modules;
    }
}
