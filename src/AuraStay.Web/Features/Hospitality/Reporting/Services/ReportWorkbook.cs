using AuraStay.Web.Features.Hospitality.Reporting.Models;
using ClosedXML.Excel;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>
/// El reporte como libro de Excel de verdad.
/// </summary>
/// <remarks>
/// <para>
/// Un <c>.xlsx</c> y no un CSV renombrado. La diferencia no es cosmética: aquí
/// los importes son <b>números</b> con formato de moneda, no texto con signo
/// de pesos, así que se suman, se ordenan y se grafican sin tocarlos. En un
/// CSV «$1,234.00» llega como texto en cuanto la configuración regional de
/// quien lo abre no coincide con la de quien lo generó, y entonces no se
/// puede sumar una columna.
/// </para>
/// <para>
/// Cuatro hojas en vez de un bloque largo, porque cada una tiene una forma
/// distinta y mezclarlas obliga a dejar columnas vacías entre secciones, que
/// es lo que rompe el autofiltro y las tablas dinámicas.
/// </para>
/// </remarks>
public static class ReportWorkbook
{
    /// <summary>El teal de AuraStay, el mismo <c>--primary-rgb</c> del panel.</summary>
    private static readonly XLColor Brand = XLColor.FromArgb(15, 118, 110);

    private const string MoneyFormat = "$#,##0.00";
    private const string PercentFormat = "0.0\"%\"";
    private const string CountFormat = "#,##0";

    /// <summary>
    /// Arma el libro y lo devuelve en bytes.
    /// </summary>
    /// <remarks>
    /// Devuelve <c>byte[]</c> y no escribe a disco: el fichero lo guarda el
    /// navegador de quien pulsa, no el servidor. Guardarlo aquí dejaría
    /// basura en la máquina que hospeda y no le serviría a nadie.
    /// </remarks>
    public static byte[] Build(
        ReportData data,
        ReportFilter filter,
        string categoryName,
        DateTime generatedAt)
    {
        using var workbook = new XLWorkbook();

        Summary(workbook, data, filter, categoryName, generatedAt);
        Units(workbook, data);
        Channels(workbook, data);
        Methods(workbook, data);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    // ───────────────────────────── hoja 1 ─────────────────────────────

    private static void Summary(
        XLWorkbook workbook,
        ReportData data,
        ReportFilter filter,
        string categoryName,
        DateTime generatedAt)
    {
        var sheet = workbook.Worksheets.Add("Resumen");
        var row = 1;

        Title(sheet, ref row, "Reporte de operación");

        Pair(sheet, ref row, "Periodo", filter.Period.Label());
        Pair(sheet, ref row, "Desde", data.Range.From.ToDateTime(TimeOnly.MinValue), "dd/mm/yyyy");
        Pair(sheet, ref row, "Hasta", data.Range.To.ToDateTime(TimeOnly.MinValue), "dd/mm/yyyy");
        Pair(sheet, ref row, "Noches del periodo", data.Range.Nights, CountFormat);
        Pair(sheet, ref row, "Categoría", categoryName);
        Pair(sheet, ref row, "Canal", filter.Channel?.Label() ?? "Todos los canales");
        Pair(sheet, ref row, "Generado", generatedAt, "dd/mm/yyyy hh:mm");

        row++;
        Title(sheet, ref row, "Indicadores");

        Pair(sheet, ref row, "Ingresos del periodo (devengado)", data.Kpis.Revenue, MoneyFormat);
        Pair(sheet, ref row, "Hospedaje", data.Kpis.Lodging, MoneyFormat);
        Pair(sheet, ref row, "Noches vendidas", data.Kpis.NightsSold, CountFormat);
        Pair(sheet, ref row, "Noches disponibles", data.Kpis.NightsAvailable, CountFormat);
        Pair(sheet, ref row, "Ocupación", data.Kpis.OccupancyPct, PercentFormat);
        Pair(sheet, ref row, "Tarifa promedio (ADR)", data.Kpis.Adr, MoneyFormat);
        Pair(sheet, ref row, "RevPAR", data.Kpis.RevPar, MoneyFormat);
        Pair(sheet, ref row, "Venta directa (web)", data.Kpis.DirectPct, PercentFormat);
        Pair(sheet, ref row, "Ahorro estimado en comisión", data.Kpis.CommissionSaved, MoneyFormat);

        row++;
        Title(sheet, ref row, "Resumen financiero");

        Pair(sheet, ref row, "Cobrado (caja)", data.Finance.Collected, MoneyFormat);
        Pair(sheet, ref row, "Reembolsos (caja)", data.Finance.Refunded, MoneyFormat);
        Pair(sheet, ref row, "Neto cobrado (caja)", data.Finance.NetCollected, MoneyFormat);
        Pair(sheet, ref row, "Saldo por cobrar", data.Finance.Outstanding, MoneyFormat);
        Pair(sheet, ref row, "Descuentos por cupones", data.Finance.Discounts, MoneyFormat);
        Pair(sheet, ref row, "Reservas con cupón", data.Finance.CouponBookings, CountFormat);

        // La misma advertencia que lleva la pantalla. El fichero viaja por
        // correo y se lee lejos del panel, así que tiene que explicarse solo:
        // quien lo abra en una semana no va a recordar por qué lo cobrado no
        // cuadra con los ingresos.
        row += 2;
        var note = sheet.Cell(row, 1);
        note.Value =
            "«Cobrado» y «reembolsos» son caja: movimientos con fecha dentro del periodo. "
            + "Los «ingresos» son devengado: la noche cuenta el día que se duerme. "
            + "Un anticipo cobrado hoy por una estancia de enero es caja de hoy e ingreso "
            + "de enero, así que las dos cifras no tienen por qué coincidir.";
        note.Style.Font.Italic = true;
        note.Style.Font.FontColor = XLColor.Gray;
        note.Style.Alignment.WrapText = true;
        sheet.Range(row, 1, row, 2).Merge();
        sheet.Row(row).Height = 60;

        sheet.Column(1).Width = 38;
        sheet.Column(2).Width = 34;
    }

    // ───────────────────────────── hoja 2 ─────────────────────────────

    private static void Units(XLWorkbook workbook, ReportData data)
    {
        var sheet = workbook.Worksheets.Add("Unidades");

        Header(sheet,
            "Unidad", "Categoría", "Noches vendidas", "Reservas", "Noches bloqueadas",
            "Noches disponibles", "Ocupación", "ADR", "Ingresos");

        var row = 2;

        foreach (var unit in data.Units)
        {
            sheet.Cell(row, 1).Value = unit.UnitName;
            sheet.Cell(row, 2).Value = unit.CategoryName;
            sheet.Cell(row, 3).Value = unit.NightsSold;
            sheet.Cell(row, 4).Value = unit.Bookings;
            sheet.Cell(row, 5).Value = unit.NightsBlocked;
            sheet.Cell(row, 6).Value = unit.NightsAvailable;
            sheet.Cell(row, 7).Value = unit.OccupancyPct;
            sheet.Cell(row, 8).Value = unit.Adr;
            sheet.Cell(row, 9).Value = unit.Revenue;
            row++;
        }

        var totals = data.Totals;

        sheet.Cell(row, 1).Value = "TOTAL";
        sheet.Cell(row, 3).Value = totals.NightsSold;
        sheet.Cell(row, 4).Value = totals.Bookings;
        sheet.Cell(row, 5).Value = totals.NightsBlocked;
        sheet.Cell(row, 6).Value = totals.NightsAvailable;
        sheet.Cell(row, 7).Value = totals.OccupancyPct;
        sheet.Cell(row, 8).Value = totals.Adr;
        sheet.Cell(row, 9).Value = totals.Revenue;

        var totalRow = sheet.Range(row, 1, row, 9);
        totalRow.Style.Font.Bold = true;
        totalRow.Style.Border.TopBorder = XLBorderStyleValues.Thin;

        if (row > 2)
        {
            sheet.Range(2, 3, row, 6).Style.NumberFormat.Format = CountFormat;
            sheet.Range(2, 7, row, 7).Style.NumberFormat.Format = PercentFormat;
            sheet.Range(2, 8, row, 9).Style.NumberFormat.Format = MoneyFormat;
        }

        Finish(sheet, row, 9, autoFilterLastRow: row - 1);
    }

    // ───────────────────────────── hoja 3 ─────────────────────────────

    private static void Channels(XLWorkbook workbook, ReportData data)
    {
        var sheet = workbook.Worksheets.Add("Canales");

        Header(sheet, "Canal", "Reservas", "Noches", "Ingresos", "% del total", "Comisión estimada");

        var row = 2;

        foreach (var channel in data.Channels)
        {
            sheet.Cell(row, 1).Value = channel.Label;
            sheet.Cell(row, 2).Value = channel.Bookings;
            sheet.Cell(row, 3).Value = channel.Nights;
            sheet.Cell(row, 4).Value = channel.Revenue;
            sheet.Cell(row, 5).Value = channel.Pct;
            sheet.Cell(row, 6).Value = channel.Commission;
            row++;
        }

        if (row > 2)
        {
            sheet.Range(2, 2, row - 1, 3).Style.NumberFormat.Format = CountFormat;
            sheet.Range(2, 4, row - 1, 4).Style.NumberFormat.Format = MoneyFormat;
            sheet.Range(2, 5, row - 1, 5).Style.NumberFormat.Format = PercentFormat;
            sheet.Range(2, 6, row - 1, 6).Style.NumberFormat.Format = MoneyFormat;
        }

        Finish(sheet, row - 1, 6, autoFilterLastRow: row - 1);
    }

    // ───────────────────────────── hoja 4 ─────────────────────────────

    private static void Methods(XLWorkbook workbook, ReportData data)
    {
        var sheet = workbook.Worksheets.Add("Métodos de pago");

        Header(sheet, "Método", "Neto cobrado", "Movimientos", "% participación");

        var row = 2;

        foreach (var method in data.Methods)
        {
            sheet.Cell(row, 1).Value = method.Label;
            sheet.Cell(row, 2).Value = method.Net;
            sheet.Cell(row, 3).Value = method.Count;
            sheet.Cell(row, 4).Value = method.Pct;
            row++;
        }

        if (row > 2)
        {
            sheet.Range(2, 2, row - 1, 2).Style.NumberFormat.Format = MoneyFormat;
            sheet.Range(2, 3, row - 1, 3).Style.NumberFormat.Format = CountFormat;
            sheet.Range(2, 4, row - 1, 4).Style.NumberFormat.Format = PercentFormat;
        }

        Finish(sheet, row - 1, 4, autoFilterLastRow: row - 1);
    }

    // ───────────────────────────── utilidades ─────────────────────────────

    private static void Title(IXLWorksheet sheet, ref int row, string text)
    {
        var cell = sheet.Cell(row, 1);
        cell.Value = text;
        cell.Style.Font.Bold = true;
        cell.Style.Font.FontSize = 12;
        cell.Style.Font.FontColor = Brand;
        row++;
    }

    private static void Pair(IXLWorksheet sheet, ref int row, string label, string value)
    {
        sheet.Cell(row, 1).Value = label;
        sheet.Cell(row, 2).Value = value;
        row++;
    }

    private static void Pair(
        IXLWorksheet sheet, ref int row, string label, decimal value, string format)
    {
        sheet.Cell(row, 1).Value = label;
        sheet.Cell(row, 2).Value = value;
        sheet.Cell(row, 2).Style.NumberFormat.Format = format;
        row++;
    }

    private static void Pair(
        IXLWorksheet sheet, ref int row, string label, double value, string format)
    {
        sheet.Cell(row, 1).Value = label;
        sheet.Cell(row, 2).Value = value;
        sheet.Cell(row, 2).Style.NumberFormat.Format = format;
        row++;
    }

    private static void Pair(
        IXLWorksheet sheet, ref int row, string label, int value, string format)
    {
        sheet.Cell(row, 1).Value = label;
        sheet.Cell(row, 2).Value = value;
        sheet.Cell(row, 2).Style.NumberFormat.Format = format;
        row++;
    }

    private static void Pair(
        IXLWorksheet sheet, ref int row, string label, DateTime value, string format)
    {
        sheet.Cell(row, 1).Value = label;
        sheet.Cell(row, 2).Value = value;
        sheet.Cell(row, 2).Style.NumberFormat.Format = format;
        row++;
    }

    private static void Header(IXLWorksheet sheet, params string[] titles)
    {
        for (var i = 0; i < titles.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = titles[i];
        }

        var header = sheet.Range(1, 1, 1, titles.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = Brand;
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = 20;
    }

    /// <summary>
    /// Congela la cabecera, pone el autofiltro y ajusta el ancho.
    /// </summary>
    /// <remarks>
    /// El autofiltro se detiene antes de la fila de totales: metida dentro
    /// del rango, Excel la ordena junto con las demás y el total acaba en
    /// mitad de la tabla.
    /// </remarks>
    private static void Finish(IXLWorksheet sheet, int lastRow, int lastColumn, int autoFilterLastRow)
    {
        sheet.SheetView.FreezeRows(1);

        if (autoFilterLastRow >= 2)
            sheet.Range(1, 1, autoFilterLastRow, lastColumn).SetAutoFilter();

        sheet.Columns(1, lastColumn).AdjustToContents();

        // AdjustToContents deja columnas de dos caracteres cuando el
        // encabezado es corto y el dato también; un mínimo evita el «###».
        foreach (var column in sheet.Columns(1, lastColumn))
        {
            if (column.Width < 12)
                column.Width = 12;
        }
    }
}
