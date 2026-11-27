using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Lee una lista de acompañantes desde una hoja de cálculo o un CSV.
/// </summary>
/// <remarks>
/// <para>
/// Existe porque teclear ciento y pico nombres de uno en uno no es captura, es
/// penitencia. Un grupo llega con su lista ya hecha, y lo que recepción
/// necesita es pegarla, no transcribirla.
/// </para>
/// <para>
/// <b>Sin dependencias.</b> Un <c>.xlsx</c> es un ZIP con XML dentro y .NET
/// trae ambas cosas, así que aquí no entra ninguna librería de Excel para leer
/// dos columnas de texto. A cambio, esto entiende el subconjunto que importa
/// —cadenas compartidas, cadenas en línea y números— y no fórmulas, formatos
/// ni fechas: lo que no sepa leer lo deja en blanco en vez de adivinar.
/// </para>
/// <para>
/// <b>Formato esperado.</b> Primera columna el nombre, segunda —opcional— el
/// tipo: cualquier cosa que empiece por «men», «niñ», «nin» o «child» cuenta
/// como menor, y lo demás como adulto. Si la primera fila parece una cabecera,
/// se salta.
/// </para>
/// </remarks>
public static class CompanionSheet
{
    private static readonly XNamespace Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    /// <summary>Techo de filas que se leen, para que un fichero enorme no tumbe el circuito.</summary>
    private const int HardRowLimit = 5_000;

    /// <summary>
    /// Resultado de la lectura: lo que se pudo entender y por qué se quedó
    /// algo fuera.
    /// </summary>
    /// <param name="Companions">Acompañantes con nombre válido, ya saneados.</param>
    /// <param name="Read">Filas con algo escrito que se llegaron a mirar.</param>
    /// <param name="Rejected">Filas con texto que no pasó el saneado de nombre.</param>
    /// <param name="Truncated">
    /// Cierto si la lista venía con más gente de la que cabe en la reserva.
    /// </param>
    public sealed record Result(
        IReadOnlyList<SheetCompanion> Companions,
        int Read,
        int Rejected,
        bool Truncated);

    /// <summary>Una fila ya entendida: nombre limpio y si es menor.</summary>
    public sealed record SheetCompanion(string Name, bool IsChild);

    /// <summary>
    /// Lee el fichero y devuelve como mucho <paramref name="capacity"/>
    /// acompañantes.
    /// </summary>
    /// <param name="content">Contenido completo del fichero, ya en memoria.</param>
    /// <param name="fileName">Se usa solo para decidir entre CSV y xlsx.</param>
    /// <param name="capacity">
    /// Cuántos caben todavía en la reserva. Lo que pase de ahí se descarta y
    /// se avisa con <see cref="Result.Truncated"/>; recortar en silencio
    /// dejaría a recepción creyendo que entró la lista entera.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// El fichero no se puede leer: no es un ZIP válido, le falta la hoja, o
    /// el XML está roto. El mensaje va en español porque se enseña tal cual.
    /// </exception>
    public static Result Read(byte[] content, string fileName, int capacity)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (capacity <= 0)
        {
            return new Result([], 0, 0, Truncated: content.Length > 0);
        }

        var rows = IsCsv(fileName)
            ? ReadCsv(content)
            : ReadXlsx(content);

        var companions = new List<SheetCompanion>();
        var read = 0;
        var rejected = 0;
        var truncated = false;

        foreach (var (rawName, rawKind) in SkipHeader(rows))
        {
            if (string.IsNullOrWhiteSpace(rawName) && string.IsNullOrWhiteSpace(rawKind))
            {
                // Fila en blanco en medio de la lista: no es un error, no cuenta.
                continue;
            }

            read++;

            // El mismo saneado que el nombre tecleado a mano. Una lista traída
            // de fuera es justo donde aparecen los caracteres invisibles y los
            // nombres de relleno.
            var name = InputSanitizer.PersonName(rawName, 80);

            if (name is null)
            {
                rejected++;
                continue;
            }

            if (companions.Count >= capacity)
            {
                truncated = true;
                continue;
            }

            companions.Add(new SheetCompanion(name, IsChild(rawKind)));
        }

        return new Result(companions, read, rejected, truncated);
    }

    private static bool IsCsv(string fileName) =>
        fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
        fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Se salta la primera fila solo si parece una cabecera.
    /// </summary>
    /// <remarks>
    /// Mirar el contenido y no asumirlo: hay listas que empiezan directamente
    /// con un nombre, y saltarla siempre perdería a una persona sin decir nada.
    /// </remarks>
    private static IEnumerable<(string? Name, string? Kind)> SkipHeader(
        IReadOnlyList<(string? Name, string? Kind)> rows)
    {
        var start = 0;

        if (rows.Count > 0 && LooksLikeHeader(rows[0].Name))
        {
            start = 1;
        }

        for (var i = start; i < rows.Count; i++)
        {
            yield return rows[i];
        }
    }

    private static bool LooksLikeHeader(string? first)
    {
        if (string.IsNullOrWhiteSpace(first))
        {
            return false;
        }

        var text = first.Trim().ToLowerInvariant();

        return text is "nombre" or "nombres" or "name" or "huésped" or "huesped"
            or "acompañante" or "acompanante" or "invitado" or "persona";
    }

    private static bool IsChild(string? kind)
    {
        if (string.IsNullOrWhiteSpace(kind))
        {
            return false;
        }

        var text = kind.Trim().ToLowerInvariant();

        return text.StartsWith("men", StringComparison.Ordinal)
            || text.StartsWith("niñ", StringComparison.Ordinal)
            || text.StartsWith("nin", StringComparison.Ordinal)
            || text.StartsWith("child", StringComparison.Ordinal)
            || text.StartsWith("kid", StringComparison.Ordinal)
            || text is "m" or "c";
    }

    // ───────────────────────────── CSV ─────────────────────────────

    /// <summary>
    /// CSV con comas o punto y coma, con comillas al estilo de siempre.
    /// </summary>
    /// <remarks>
    /// El separador se decide por la primera línea: Excel en español exporta
    /// con punto y coma, y rechazar eso obligaría a recepción a reexportar.
    /// </remarks>
    private static List<(string? Name, string? Kind)> ReadCsv(byte[] content)
    {
        // Excel marca el BOM; sin él, UTF-8 es la apuesta correcta hoy.
        var text = new UTF8Encoding(false).GetString(StripBom(content));
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        var separator = lines.Length > 0 && CountOutsideQuotes(lines[0], ';') > CountOutsideQuotes(lines[0], ',')
            ? ';'
            : ',';

        var rows = new List<(string?, string?)>();

        foreach (var line in lines.Take(HardRowLimit))
        {
            var fields = SplitCsvLine(line, separator);

            rows.Add((
                fields.Count > 0 ? fields[0] : null,
                fields.Count > 1 ? fields[1] : null));
        }

        return rows;
    }

    private static byte[] StripBom(byte[] content) =>
        content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF
            ? content[3..]
            : content;

    private static int CountOutsideQuotes(string line, char candidate)
    {
        var count = 0;
        var quoted = false;

        foreach (var c in line)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == candidate && !quoted)
            {
                count++;
            }
        }

        return count;
    }

    private static List<string> SplitCsvLine(string line, char separator)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];

            if (c == '"')
            {
                // Dos comillas seguidas dentro de un campo entrecomillado son
                // una comilla literal.
                if (quoted && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (c == separator && !quoted)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());

        return fields;
    }

    // ───────────────────────────── XLSX ─────────────────────────────

    private static List<(string? Name, string? Kind)> ReadXlsx(byte[] content)
    {
        using var buffer = new MemoryStream(content, writable: false);

        ZipArchive archive;

        try
        {
            archive = new ZipArchive(buffer, ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            throw new InvalidOperationException(
                "Ese fichero no es un Excel (.xlsx) ni un CSV. Si lo exportaste como .xls, vuelve a guardarlo como .xlsx.");
        }

        using (archive)
        {
            var shared = ReadSharedStrings(archive);
            var sheet = FirstSheet(archive)
                ?? throw new InvalidOperationException(
                    "El Excel no trae ninguna hoja que se pueda leer.");

            return ReadSheet(sheet, shared);
        }
    }

    /// <summary>
    /// La primera hoja por nombre de entrada.
    /// </summary>
    /// <remarks>
    /// No se resuelve el orden real del libro a través de <c>workbook.xml</c>
    /// y sus relaciones: para una lista de nombres, la hoja 1 es la hoja, y
    /// montar la indirección completa sería pagar el precio de una librería
    /// sin tener una.
    /// </remarks>
    private static ZipArchiveEntry? FirstSheet(ZipArchive archive) =>
        archive.Entries
            .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)
                     && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

    /// <summary>
    /// La tabla de cadenas compartidas: Excel guarda cada texto una vez y las
    /// celdas apuntan a su índice.
    /// </summary>
    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");

        if (entry is null)
        {
            return [];
        }

        using var stream = entry.Open();
        var doc = Load(stream);

        return [.. doc.Root?
            .Elements(Ns + "si")
            .Select(si => string.Concat(si.Descendants(Ns + "t").Select(t => t.Value)))
            ?? []];
    }

    private static List<(string? Name, string? Kind)> ReadSheet(
        ZipArchiveEntry entry,
        List<string> shared)
    {
        using var stream = entry.Open();
        var doc = Load(stream);

        var rows = new List<(string?, string?)>();

        var data = doc.Root?.Element(Ns + "sheetData");

        if (data is null)
        {
            return rows;
        }

        foreach (var row in data.Elements(Ns + "row").Take(HardRowLimit))
        {
            string? name = null;
            string? kind = null;

            foreach (var cell in row.Elements(Ns + "c"))
            {
                // La columna sale de la referencia ("B7"), no del orden: Excel
                // se salta las celdas vacías, así que contar posiciones
                // correría los valores una columna a la izquierda.
                var column = ColumnIndex((string?)cell.Attribute("r"));

                if (column is not (0 or 1))
                {
                    continue;
                }

                var value = CellValue(cell, shared);

                if (column == 0)
                {
                    name = value;
                }
                else
                {
                    kind = value;
                }
            }

            rows.Add((name, kind));
        }

        return rows;
    }

    private static XDocument Load(Stream stream)
    {
        try
        {
            // Sin resolver entidades externas ni DTD: el fichero es de fuera.
            return XDocument.Load(stream, LoadOptions.None);
        }
        catch (System.Xml.XmlException)
        {
            throw new InvalidOperationException(
                "El Excel está dañado y no se pudo leer. Prueba a abrirlo y volver a guardarlo.");
        }
    }

    private static string? CellValue(XElement cell, List<string> shared)
    {
        var type = (string?)cell.Attribute("t");

        if (type == "inlineStr")
        {
            return string.Concat(cell.Descendants(Ns + "t").Select(t => t.Value));
        }

        var raw = cell.Element(Ns + "v")?.Value;

        if (raw is null)
        {
            return null;
        }

        if (type == "s")
        {
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
                && index >= 0
                && index < shared.Count
                    ? shared[index]
                    : null;
        }

        // Números y cualquier otro tipo se devuelven como vinieron: no se
        // interpretan fechas ni formatos, porque aquí solo se esperan nombres.
        return raw;
    }

    /// <summary>
    /// Índice de columna a partir de la referencia de celda: <c>A1</c> → 0,
    /// <c>B7</c> → 1, <c>AA2</c> → 26.
    /// </summary>
    /// <returns><c>-1</c> si la referencia falta o no se entiende.</returns>
    private static int ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return -1;
        }

        var index = 0;
        var letters = 0;

        foreach (var c in reference)
        {
            if (c is >= 'A' and <= 'Z')
            {
                index = (index * 26) + (c - 'A' + 1);
                letters++;
            }
            else if (c is >= 'a' and <= 'z')
            {
                index = (index * 26) + (c - 'a' + 1);
                letters++;
            }
            else
            {
                break;
            }
        }

        return letters == 0 ? -1 : index - 1;
    }
}
