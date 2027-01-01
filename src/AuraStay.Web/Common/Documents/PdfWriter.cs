using System.Globalization;
using System.Text;

namespace AuraStay.Web.Common.Documents;

/// <summary>Escribe las hojas en un archivo PDF.</summary>
public static class PdfWriter
{
    private const int FirstFreeObject = 6;

    private static readonly Encoding Western = CodePagesEncodingProvider.Instance.GetEncoding(1252, new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback)!;

    public static byte[] Write(Sheet sheet, string title)
    {
        var images = sheet.Pages.SelectMany(p => p.Items).OfType<SheetPicture>().Select(p => p.Image).Distinct().ToList();
        var firstPage = FirstFreeObject + images.Count;
        var kids = string.Join(' ', Enumerable.Range(0, sheet.Pages.Count).Select(i => $"{firstPage + i * 2} 0 R"));
        var pictures = images.Count == 0 ? "" : $" /XObject << {string.Join(' ', images.Select((_, i) => $"/I{i} {FirstFreeObject + i} 0 R"))} >>";

        var file = new MemoryStream();
        List<long> offsets = [];
        Put(file, "%PDF-1.4\n");
        Add("<< /Type /Catalog /Pages 2 0 R >>");
        Add($"<< /Type /Pages /Kids [{kids}] /Count {sheet.Pages.Count} >>");
        Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        Add($"<< /Title <FEFF{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(title))}> /Producer (AuraStay) >>");
        foreach (var image in images)
            Add($"<< /Type /XObject /Subtype /Image /Width {image.Width} /Height {image.Height} /ColorSpace /{(image.IsGray ? "DeviceGray" : "DeviceRGB")} /BitsPerComponent 8 /Filter /DCTDecode /Length {image.Content.Length} >>", image.Content);
        foreach (var page in sheet.Pages)
        {
            Add(string.Create(CultureInfo.InvariantCulture, $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Sheet.Width} {Sheet.Height}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >>{pictures} >> /Contents {offsets.Count + 2} 0 R >>"));
            var content = Encoding.ASCII.GetBytes(string.Concat(page.Items.Select(item => Draw(item, images))));
            Add($"<< /Length {content.Length} >>", content);
        }

        var table = file.Length;
        Put(file, string.Create(CultureInfo.InvariantCulture, $"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n"));
        offsets.ForEach(offset => Put(file, string.Create(CultureInfo.InvariantCulture, $"{offset:0000000000} 00000 n \n")));
        Put(file, string.Create(CultureInfo.InvariantCulture, $"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R /Info 5 0 R >>\nstartxref\n{table}\n%%EOF\n"));
        return file.ToArray();

        void Add(string head, byte[]? stream = null)
        {
            offsets.Add(file.Length);
            Put(file, string.Create(CultureInfo.InvariantCulture, $"{offsets.Count} 0 obj\n{head}\n"));
            if (stream is not null)
            {
                Put(file, "stream\n");
                file.Write(stream);
                Put(file, "\nendstream\n");
            }
            Put(file, "endobj\n");
        }
    }

    private static string Draw(SheetItem item, List<SheetJpeg> images) => item switch
    {
        SheetText text => Text(text),
        SheetShape shape => Shape(shape),
        SheetPicture picture => string.Create(CultureInfo.InvariantCulture, $"q {picture.Width:0.##} 0 0 {picture.Height:0.##} {picture.X:0.##} {Sheet.Height - picture.Y - picture.Height:0.##} cm /I{images.IndexOf(picture.Image)} Do Q\n"),
        _ => ""
    };

    private static string Text(SheetText text)
    {
        var width = text.Align == SheetAlign.Left ? 0 : Helvetica.Measure(text.Text, text.Size, text.Bold);
        var from = text.X - (text.Align == SheetAlign.Center ? width / 2 : width);
        return string.Create(CultureInfo.InvariantCulture, $"BT /{(text.Bold ? "F2" : "F1")} {text.Size:0.##} Tf {Paint(text.Color)} rg {from:0.##} {Sheet.Height - text.Y:0.##} Td <{Convert.ToHexString(Western.GetBytes(text.Text))}> Tj ET\n");
    }

    private static string Shape(SheetShape shape)
    {
        var path = string.Concat(shape.Path.Steps.Select(step =>
            string.Concat(step.Points.Select((p, i) => (i % 2 == 0 ? p : Sheet.Height - p).ToString("0.##", CultureInfo.InvariantCulture) + " ")) + step.Kind switch { 'M' => "m ", 'L' => "l ", 'C' => "c ", _ => "h " }));
        var fill = shape.Fill is { } inside ? $"{Paint(inside)} rg " : "";
        var border = shape.Border is { } line ? $"{Paint(line)} RG {(shape.Dashed ? "[3 4] 0 d " : "")}" : "";
        return $"q {fill}{border}{path}{(shape.Fill, shape.Border) switch { (not null, not null) => "B", (not null, null) => "f", _ => "S" }} Q\n";
    }

    private static string Paint(SheetColor color) => string.Create(CultureInfo.InvariantCulture, $"{color.Red / 255d:0.###} {color.Green / 255d:0.###} {color.Blue / 255d:0.###}");

    private static void Put(MemoryStream file, string text) => file.Write(Encoding.ASCII.GetBytes(text));
}
