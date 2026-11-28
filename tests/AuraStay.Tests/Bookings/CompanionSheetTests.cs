using System.IO.Compression;
using System.Text;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// Lectura de la lista de acompañantes que sube recepción.
/// </summary>
/// <remarks>
/// <para>
/// Es código que recibe un fichero de fuera, así que lo que se prueba no es
/// solo que entienda un Excel bien formado: también que <b>no se invente
/// nada</b> con uno que no lo está. Una lista de ciento treinta personas que
/// entra con los nombres corridos una columna, o con treinta filas perdidas en
/// silencio, es peor que un error.
/// </para>
/// <para>
/// Los <c>.xlsx</c> se construyen aquí a mano porque el lector tampoco usa
/// ninguna librería: si se probara con ficheros generados por la misma
/// librería que los lee, la prueba solo diría que es consistente consigo
/// misma.
/// </para>
/// </remarks>
public class CompanionSheetTests
{
    private const int Capacity = 200;

    // ───────────────────────────── CSV ─────────────────────────────

    [Fact]
    public void A_csv_with_name_and_type_is_read_whole()
    {
        var result = ReadCsv("""
            Nombre,Tipo
            Ana Ruiz,Adulto
            Beto Salas,Menor
            Carla Nieto,
            """);

        Assert.Equal(3, result.Companions.Count);
        Assert.Equal(0, result.Rejected);
        Assert.False(result.Truncated);

        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.False(result.Companions[0].IsChild);

        Assert.Equal("Beto Salas", result.Companions[1].Name);
        Assert.True(result.Companions[1].IsChild);

        // Sin tipo se cuenta como adulto: es lo que paga tarifa completa, y
        // equivocarse hacia el lado caro se nota y se corrige.
        Assert.False(result.Companions[2].IsChild);
    }

    /// <summary>
    /// Excel en español exporta con punto y coma, y rechazarlo obligaría a
    /// recepción a reexportar el fichero.
    /// </summary>
    [Fact]
    public void A_semicolon_csv_is_understood_just_the_same()
    {
        var result = ReadCsv("""
            Nombre;Tipo
            Ana Ruiz;Menor
            """);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.True(result.Companions[0].IsChild);
    }

    /// <summary>
    /// Una coma dentro de un campo entrecomillado no puede partirlo en dos.
    /// </summary>
    /// <remarks>
    /// El nombre llega entero y luego el saneado le quita la coma, que no es
    /// un carácter de nombre. Lo que esta prueba vigila es lo anterior: que
    /// «Ruiz, Ana» no se lea como el nombre «Ruiz» y el tipo « Ana», que es
    /// como se corren todas las columnas de la lista.
    /// </remarks>
    [Fact]
    public void Quotes_keep_the_comma_from_splitting_the_field()
    {
        var result = ReadCsv("\"Ruiz, Ana\",Menor");

        Assert.Single(result.Companions);
        Assert.Equal("Ruiz Ana", result.Companions[0].Name);

        // El tipo siguió en su columna: si la coma hubiera partido el campo,
        // «Menor» habría caído en una tercera que nadie lee.
        Assert.True(result.Companions[0].IsChild);
    }

    /// <summary>
    /// Hay listas que empiezan directamente con un nombre. Saltar siempre la
    /// primera fila perdería a una persona sin decir nada.
    /// </summary>
    [Fact]
    public void Without_a_header_the_first_row_is_not_lost()
    {
        var result = ReadCsv("""
            Ana Ruiz,Adulto
            Beto Salas,Adulto
            """);

        Assert.Equal(2, result.Companions.Count);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
    }

    [Fact]
    public void An_english_header_is_skipped_too()
    {
        var result = ReadCsv("""
            Name,Kind
            Ana Ruiz,Adulto
            """);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
    }

    [Fact]
    public void Blank_rows_do_not_count_as_read()
    {
        var result = ReadCsv("Ana Ruiz,Adulto\n,\n\nBeto Salas,Adulto");

        Assert.Equal(2, result.Companions.Count);
        Assert.Equal(2, result.Read);
        Assert.Equal(0, result.Rejected);
    }

    /// <summary>
    /// El mismo saneado que el nombre tecleado a mano: una lista traída de
    /// fuera es justo donde aparece la basura.
    /// </summary>
    /// <remarks>
    /// El saneador no pone mínimo de longitud, así que una inicial suelta pasa
    /// —igual que si se tecleara en el formulario—. Lo que no pasa es algo que
    /// no sea un nombre.
    /// </remarks>
    [Theory]
    [InlineData("123456")]       // no es un nombre
    [InlineData("   ")]          // solo espacios con algo en la segunda columna
    [InlineData("!!!")]          // ni una letra
    public void What_is_not_a_name_is_discarded_and_counted(string candidate)
    {
        var result = ReadCsv($"Ana Ruiz,Adulto\n{candidate},Adulto");

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.Equal(2, result.Read);
        Assert.Equal(1, result.Rejected);
    }

    /// <summary>
    /// Recortar en silencio dejaría a recepción creyendo que entró la lista
    /// entera.
    /// </summary>
    [Fact]
    public void What_does_not_fit_is_cut_and_reported()
    {
        var lines = string.Join('\n', Enumerable.Range(1, 10).Select(i => $"Persona Numero{i},Adulto"));

        var result = CompanionSheet.Read(Bytes(lines), "lista.csv", capacity: 4);

        Assert.Equal(4, result.Companions.Count);
        Assert.True(result.Truncated);
        Assert.Equal(10, result.Read);
    }

    [Fact]
    public void With_room_for_nobody_nothing_is_read_but_it_is_reported()
    {
        var result = CompanionSheet.Read(Bytes("Ana Ruiz,Adulto"), "lista.csv", capacity: 0);

        Assert.Empty(result.Companions);
        Assert.True(result.Truncated);
    }

    [Theory]
    [InlineData("Menor", true)]
    [InlineData("menor", true)]
    [InlineData("Niño", true)]
    [InlineData("nino", true)]
    [InlineData("Child", true)]
    [InlineData("M", true)]
    [InlineData("Adulto", false)]
    [InlineData("adult", false)]
    [InlineData("", false)]
    [InlineData("qué", false)]
    public void The_type_is_recognised_written_several_ways(string kind, bool expected)
    {
        var result = ReadCsv($"Ana Ruiz,{kind}");

        Assert.Single(result.Companions);
        Assert.Equal(expected, result.Companions[0].IsChild);
    }

    // ───────────────────────────── XLSX ─────────────────────────────

    [Fact]
    public void An_xlsx_with_shared_strings_is_read()
    {
        var file = Xlsx(
            shared: ["Nombre", "Tipo", "Ana Ruiz", "Menor", "Beto Salas", "Adulto"],
            rows:
            [
                [("A1", "s", "0"), ("B1", "s", "1")],
                [("A2", "s", "2"), ("B2", "s", "3")],
                [("A3", "s", "4"), ("B3", "s", "5")]
            ]);

        var result = CompanionSheet.Read(file, "grupo.xlsx", Capacity);

        Assert.Equal(2, result.Companions.Count);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.True(result.Companions[0].IsChild);
        Assert.Equal("Beto Salas", result.Companions[1].Name);
        Assert.False(result.Companions[1].IsChild);
    }

    /// <summary>
    /// Excel se salta las celdas vacías en vez de escribirlas, así que contar
    /// posiciones correría los valores una columna a la izquierda.
    /// </summary>
    [Fact]
    public void An_omitted_empty_cell_does_not_shift_the_columns()
    {
        var file = Xlsx(
            shared: ["Ana Ruiz", "Menor"],
            rows:
            [
                // Sin celda en A: el tipo está en B y no debe leerse como nombre.
                [("B1", "s", "1")],
                [("A2", "s", "0"), ("B2", "s", "1")]
            ]);

        var result = CompanionSheet.Read(file, "grupo.xlsx", Capacity);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.True(result.Companions[0].IsChild);
    }

    [Fact]
    public void An_inline_string_is_understood_too()
    {
        var file = XlsxInline([("Ana Ruiz", "Menor")]);

        var result = CompanionSheet.Read(file, "grupo.xlsx", Capacity);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
        Assert.True(result.Companions[0].IsChild);
    }

    /// <summary>
    /// Un índice que apunta fuera de la tabla no puede devolver el texto de
    /// otra celda ni reventar.
    /// </summary>
    [Fact]
    public void An_out_of_range_string_index_invents_no_text()
    {
        var file = Xlsx(
            shared: ["Ana Ruiz"],
            rows:
            [
                [("A1", "s", "0")],
                [("A2", "s", "99")]
            ]);

        var result = CompanionSheet.Read(file, "grupo.xlsx", Capacity);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
    }

    /// <summary>
    /// Un .xls antiguo renombrado a .xlsx no es un ZIP, y el mensaje tiene que
    /// decir qué hacer en vez de enseñar una excepción.
    /// </summary>
    [Fact]
    public void A_file_that_is_not_a_zip_is_explained_in_spanish()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => CompanionSheet.Read(Bytes("esto no es un zip"), "grupo.xlsx", Capacity));

        Assert.Contains(".xlsx", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_zip_without_a_sheet_inside_is_explained_in_spanish()
    {
        using var buffer = new MemoryStream();

        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "docProps/app.xml", "<Properties />");
        }

        var error = Assert.Throws<InvalidOperationException>(
            () => CompanionSheet.Read(buffer.ToArray(), "grupo.xlsx", Capacity));

        Assert.Contains("hoja", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Broken_xml_is_explained_in_spanish()
    {
        using var buffer = new MemoryStream();

        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "xl/worksheets/sheet1.xml", "<worksheet><sheetData>");
        }

        var error = Assert.Throws<InvalidOperationException>(
            () => CompanionSheet.Read(buffer.ToArray(), "grupo.xlsx", Capacity));

        Assert.Contains("dañado", error.Message, StringComparison.Ordinal);
    }

    // ───────────────────────────── Andamiaje ─────────────────────────────

    private static CompanionSheet.Result ReadCsv(string content) =>
        CompanionSheet.Read(Bytes(content), "lista.csv", Capacity);

    private static byte[] Bytes(string content) => Encoding.UTF8.GetBytes(content);

    /// <summary>
    /// Un <c>.xlsx</c> mínimo: la hoja y, si hace falta, la tabla de cadenas
    /// compartidas. Es lo único que el lector mira.
    /// </summary>
    private static byte[] Xlsx(
        IReadOnlyList<string> shared,
        IReadOnlyList<IReadOnlyList<(string Ref, string? Type, string Value)>> rows)
    {
        using var buffer = new MemoryStream();

        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sst = new StringBuilder(
                """<sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">""");

            foreach (var text in shared)
            {
                sst.Append("<si><t>").Append(Escape(text)).Append("</t></si>");
            }

            sst.Append("</sst>");
            Write(zip, "xl/sharedStrings.xml", sst.ToString());

            var sheet = new StringBuilder(
                """<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");

            for (var i = 0; i < rows.Count; i++)
            {
                sheet.Append("<row r=\"").Append(i + 1).Append("\">");

                foreach (var (cellRef, type, value) in rows[i])
                {
                    sheet.Append("<c r=\"").Append(cellRef).Append('"');

                    if (type is not null)
                    {
                        sheet.Append(" t=\"").Append(type).Append('"');
                    }

                    sheet.Append("><v>").Append(Escape(value)).Append("</v></c>");
                }

                sheet.Append("</row>");
            }

            sheet.Append("</sheetData></worksheet>");
            Write(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
        }

        return buffer.ToArray();
    }

    private static byte[] XlsxInline(IReadOnlyList<(string Name, string Kind)> rows)
    {
        using var buffer = new MemoryStream();

        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sheet = new StringBuilder(
                """<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");

            for (var i = 0; i < rows.Count; i++)
            {
                sheet.Append("<row r=\"").Append(i + 1).Append("\">")
                     .Append("<c r=\"A").Append(i + 1).Append("\" t=\"inlineStr\"><is><t>")
                     .Append(Escape(rows[i].Name)).Append("</t></is></c>")
                     .Append("<c r=\"B").Append(i + 1).Append("\" t=\"inlineStr\"><is><t>")
                     .Append(Escape(rows[i].Kind)).Append("</t></is></c>")
                     .Append("</row>");
            }

            sheet.Append("</sheetData></worksheet>");
            Write(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
        }

        return buffer.ToArray();
    }

    private static void Write(ZipArchive zip, string path, string content)
    {
        using var stream = zip.CreateEntry(path).Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string Escape(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal);
}
