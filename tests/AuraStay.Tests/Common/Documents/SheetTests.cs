using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AuraStay.Web.Common.Documents;
using Xunit;

namespace AuraStay.Tests.Common.Documents;

/// <summary>Un documento dibujado una vez y escrito en PDF y en SVG.</summary>
public sealed class SheetTests
{
    private static readonly SheetColor Ink = new(0, 0, 0);

    /// <summary>La cabecera de un JPEG de 40 × 20 en color.</summary>
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 1, 0xFF, 0xC0, 0, 17, 8, 0, 20, 0, 40, 3, 1, 0x22, 0, 0xFF, 0xD9];

    private static Sheet Sample()
    {
        var sheet = new Sheet();
        sheet.Last.Text(40, 40, "Cabaña Peñón · $1,200.00", 12, Ink);
        sheet.Last.Picture(0, 0, 100, 100, SheetJpeg.Read(Jpeg, "/logo?v=1&x=2")!);
        sheet.AddPage();
        sheet.Last.Shape(SheetPath.Circle(50, 50, 20), Ink, Ink, dashed: true);
        return sheet;
    }

    /// <summary>Un lector encuentra cada objeto por su posición: si una falla, el archivo no abre.</summary>
    [Fact]
    public void Every_object_is_where_the_index_says()
    {
        var file = Encoding.Latin1.GetString(PdfWriter.Write(Sample(), "Número 1"));

        var start = int.Parse(Regex.Match(file, @"startxref\n(\d+)").Groups[1].Value);
        Assert.StartsWith("xref", file[start..]);
        var offsets = Regex.Matches(file[start..], @"(\d{10}) 00000 n").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.Equal(10, offsets.Count);
        Assert.All(offsets.Select((offset, i) => (offset, i)), x => Assert.StartsWith($"{x.i + 1} 0 obj", file[x.offset..]));
        var streams = Regex.Matches(file, @"/Length (\d+) >>\nstream\n(.*?)\nendstream", RegexOptions.Singleline);
        Assert.Equal(3, streams.Count);
        Assert.All(streams, m => Assert.Equal(int.Parse(m.Groups[1].Value), m.Groups[2].Length));
        Assert.All(Regex.Matches(file, @"/Contents (\d+) 0 R"), m => Assert.StartsWith("<< /Length", file[offsets[int.Parse(m.Groups[1].Value) - 1]..].Split('\n')[1]));
        Assert.Contains("/Count 2", file);
        Assert.Contains("F1F3", file);
    }

    /// <summary>Lo que escribe un cliente no puede meter código en la pantalla.</summary>
    [Fact]
    public void The_svg_escapes_what_people_write()
    {
        var sheet = Sample();
        sheet.Pages[0].Text(0, 0, "<script>alert('x')</script> & más", 9, Ink);

        var svg = SvgWriter.Write(sheet.Pages[0], "Hoja \"1\"");

        Assert.DoesNotContain("<script", svg);
        Assert.Contains("<script>alert('x')</script> & más", XDocument.Parse(svg).Root!.Value);
    }

    /// <summary>El logo sale completo y centrado, sin estirarse.</summary>
    [Fact]
    public void A_picture_keeps_its_proportions()
    {
        var picture = Assert.Single(Sample().Pages[0].Items.OfType<SheetPicture>());

        Assert.Equal((0d, 25d, 100d, 50d), (picture.X, picture.Y, picture.Width, picture.Height));
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xC0, 0, 17, 8, 0, 20, 0, 40, 4, 1 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF })]
    public void What_a_pdf_cannot_carry_is_not_an_image(byte[] content) => Assert.Null(SheetJpeg.Read(content, ""));

    [Fact]
    public void Long_text_is_split_to_fit()
    {
        var lines = Helvetica.Wrap("Una descripción larga con unapalabramuylargaquenocabeenelrenglon y más", 80, 10);

        Assert.All(lines, l => Assert.True(Helvetica.Measure(l, 10) <= 80));
        Assert.Equal("Unadescripciónlargaconunapalabramuylargaquenocabeenelrenglonymás", string.Concat(lines).Replace(" ", ""));
    }

    [Fact]
    public void Accented_letters_measure_like_the_plain_ones() => Assert.Equal(Helvetica.Measure("nacion", 10), Helvetica.Measure("ñáción", 10));
}
