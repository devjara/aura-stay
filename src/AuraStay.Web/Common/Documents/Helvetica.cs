using System.Text;

namespace AuraStay.Web.Common.Documents;

/// <summary>Lo que mide un texto en Helvetica, la letra que todo lector de PDF ya trae.</summary>
public static class Helvetica
{
    private const int FirstChar = 32;
    private const int DefaultGlyph = 556;

    private static readonly int[] Regular =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278, 556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556, 556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584
    ];

    private static readonly int[] Bold =
    [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278, 556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778, 667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611, 611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584
    ];

    public static double Measure(string text, double size, bool bold = false) => Printable(text).Sum(c => Glyph(c, bold)) * size / 1000d;

    /// <summary>Parte un texto en los renglones que caben. Una palabra más larga que el renglón se corta.</summary>
    public static IReadOnlyList<string> Wrap(string text, double width, double size, bool bold = false)
    {
        List<string> lines = [];
        var line = "";
        foreach (var word in Printable(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var next = line.Length == 0 ? word : $"{line} {word}";
            if (Measure(next, size, bold) <= width)
            {
                line = next;
                continue;
            }
            if (line.Length > 0)
                lines.Add(line);
            line = word;
            while (line.Length > 1 && Measure(line, size, bold) > width)
            {
                var fits = Enumerable.Range(1, line.Length - 1).TakeWhile(n => Measure(line[..n], size, bold) <= width).DefaultIfEmpty(1).Last();
                lines.Add(line[..fits]);
                line = line[fits..];
            }
        }
        lines.Add(line);
        return lines;
    }

    /// <summary>El texto en un solo renglón, sin caracteres de control.</summary>
    public static string Printable(string text) => string.Concat(text.Normalize(NormalizationForm.FormC).Select(c => char.IsControl(c) || char.IsWhiteSpace(c) ? ' ' : c));

    /// <summary>Lo que mide una letra. Las acentuadas miden como la suya sin acento.</summary>
    private static int Glyph(char letter, bool bold)
    {
        var widths = bold ? Bold : Regular;
        var plain = letter < 128 ? letter : letter.ToString().Normalize(NormalizationForm.FormD)[0];
        return plain - FirstChar is var at && at >= 0 && at < widths.Length ? widths[at] : letter == '·' ? 278 : DefaultGlyph;
    }
}
