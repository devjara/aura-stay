using System.Globalization;
using System.Net;
using System.Text;

namespace AuraStay.Web.Common.Documents;

/// <summary>Una hoja como SVG, para enseñarla en pantalla igual que saldrá en el PDF.</summary>
public static class SvgWriter
{
    public static string Write(SheetPage page, string label)
    {
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Sheet.Width} {Sheet.Height}\" role=\"group\" aria-label=\"{Safe(label)}\" font-family=\"Helvetica, Arial, sans-serif\">");
        foreach (var item in page.Items)
            svg.Append(item switch
            {
                SheetText text => Text(text),
                SheetShape shape => Shape(shape),
                SheetPicture picture => string.Create(CultureInfo.InvariantCulture, $"<image x=\"{picture.X:0.##}\" y=\"{picture.Y:0.##}\" width=\"{picture.Width:0.##}\" height=\"{picture.Height:0.##}\" href=\"{Safe(picture.Image.Url)}\"/>"),
                _ => ""
            });
        return svg.Append("</svg>").ToString();
    }

    private static string Text(SheetText text) => string.Create(CultureInfo.InvariantCulture,
        $"<text x=\"{text.X:0.##}\" y=\"{text.Y:0.##}\" font-size=\"{text.Size:0.##}\" fill=\"{Paint(text.Color)}\" font-weight=\"{(text.Bold ? 700 : 400)}\" text-anchor=\"{text.Align switch { SheetAlign.Right => "end", SheetAlign.Center => "middle", _ => "start" }}\">{Safe(text.Text)}</text>");

    private static string Shape(SheetShape shape)
    {
        var path = string.Concat(shape.Path.Steps.Select(step => step.Kind + string.Join(' ', step.Points.Select(p => p.ToString("0.##", CultureInfo.InvariantCulture)))));
        return $"<path d=\"{path}\" fill=\"{(shape.Fill is { } fill ? Paint(fill) : "none")}\"{(shape.Border is { } border ? $" stroke=\"{Paint(border)}\"{(shape.Dashed ? " stroke-dasharray=\"3 4\"" : "")}" : "")}/>";
    }

    private static string Paint(SheetColor color) => $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}";

    private static string Safe(string text) => WebUtility.HtmlEncode(text);
}
