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
    public void Un_csv_con_nombre_y_tipo_se_lee_entero()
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
    public void Un_csv_con_punto_y_coma_se_entiende_igual()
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
    public void Las_comillas_impiden_que_la_coma_parta_el_campo()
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
    public void Sin_cabecera_no_se_pierde_la_primera_fila()
    {
        var result = ReadCsv("""
            Ana Ruiz,Adulto
            Beto Salas,Adulto
            """);

        Assert.Equal(2, result.Companions.Count);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
    }

    [Fact]
    public void Una_cabecera_en_ingles_tambien_se_salta()
    {
        var result = ReadCsv("""
            Name,Kind
            Ana Ruiz,Adulto
            """);

        Assert.Single(result.Companions);
        Assert.Equal("Ana Ruiz", result.Companions[0].Name);
    }

    [Fact]
    public void Las_filas_en_blanco_no_cuentan_como_leidas()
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
    public void Lo_que_no_es_un_nombre_se_descarta_y_se_cuenta(string candidate)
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
    public void Lo_que_no_cabe_se_corta_y_se_avisa()
    {
        var lines = string.Join('\n', Enumerable.Range(1, 10).Select(i => $"Persona Numero{i},Adulto"));

        var result = CompanionSheet.Read(Bytes(lines), "lista.csv", capacity: 4);

        Assert.Equal(4, result.Companions.Count);
        Assert.True(result.Truncated);
        Assert.Equal(10, result.Read);
    }

    [Fact]
    public void Sin_sitio_para_nadie_no_se_lee_nada_pero_se_avisa()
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
    public void El_tipo_se_reconoce_escrito_de_varias_formas(string kind, bool expected)
    {
        var result = ReadCsv($"Ana Ruiz,{kind}");

        Assert.Single(result.Companions);
        Assert.Equal(expected, result.Companions[0].IsChild);
    }

    // ───────────────────────────── XLSX ─────────────────────────────

    [Fact]
    public void Un_xlsx_con_cadenas_compartidas_se_lee()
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
    public void Una_celda_vacia_omitida_no_corre_las_columnas()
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
    public void Una_cadena_en_linea_tambien_se_entiende()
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
    public void Un_indice_de_cadena_fuera_de_rango_no_inventa_texto()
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
    public void Un_fichero_que_no_es_un_zip_se_explica_en_espanol()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => CompanionSheet.Read(Bytes("esto no es un zip"), "grupo.xlsx", Capacity));

        Assert.Contains(".xlsx", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_zip_sin_hoja_dentro_se_explica_en_espanol()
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
    public void Un_xml_roto_se_explica_en_espanol()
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
