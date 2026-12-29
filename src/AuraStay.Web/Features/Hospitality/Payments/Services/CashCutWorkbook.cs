using AuraStay.Web.Features.Hospitality.Payments.Models;
using ClosedXML.Excel;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Los cortes de caja como libro de Excel: una hoja de cortes y otra con sus salidas.
/// </summary>
public static class CashCutWorkbook
{
    private static readonly XLColor Brand = XLColor.FromArgb(15, 118, 110);
    private const string MoneyFormat = "$#,##0.00";
    private const string DateFormat = "dd/mm/yyyy hh:mm";

    public static byte[] Build(IReadOnlyList<CashCutRow> cuts)
    {
        using var workbook = new XLWorkbook();
        Cuts(workbook, cuts);
        Outflows(workbook, cuts);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void Cuts(XLWorkbook workbook, IReadOnlyList<CashCutRow> cuts)
    {
        var sheet = workbook.Worksheets.Add("Cortes");
        Header(sheet, "Corte", "Tipo", "Caja", "Fecha", "Contó", "Recibió", "Fondo de apertura", "Esperado", "Contado", "Diferencia", "Observaciones");
        var row = 2;
        foreach (var cut in cuts)
        {
            sheet.Cell(row, 1).Value = cut.Code;
            sheet.Cell(row, 2).Value = cut.KindLabel;
            sheet.Cell(row, 3).Value = cut.Shift.Code;
            sheet.Cell(row, 4).Value = cut.CountedBy.At.DateTime;
            sheet.Cell(row, 5).Value = cut.CountedBy.Name;
            sheet.Cell(row, 6).Value = cut.ReceivedBy?.Name ?? "Sin asignar";
            sheet.Cell(row, 7).Value = cut.Shift.OpeningFloat;
            sheet.Cell(row, 8).Value = cut.Shift.ExpectedCash;
            sheet.Cell(row, 9).Value = cut.CountedCash;
            sheet.Cell(row, 10).Value = cut.Difference;
            sheet.Cell(row, 11).Value = cut.Notes;
            row++;
        }
        Finish(sheet, row, 11, dateColumn: 4, firstMoney: 7, lastMoney: 10);
    }

    /// <summary>
    /// Una caja con cortes X y Z repite sus salidas en cada corte: aquí van una sola vez.
    /// </summary>
    private static void Outflows(XLWorkbook workbook, IReadOnlyList<CashCutRow> cuts)
    {
        var sheet = workbook.Worksheets.Add("Salidas");
        Header(sheet, "Caja", "Fecha", "Concepto", "Origen", "Registró", "Importe");
        var row = 2;
        foreach (var (shift, outflow) in cuts.SelectMany(c => c.Shift.Outflows.Select(o => (c.Shift.Code, o))).DistinctBy(x => x.o.Id))
        {
            sheet.Cell(row, 1).Value = shift;
            sheet.Cell(row, 2).Value = outflow.At.DateTime;
            sheet.Cell(row, 3).Value = outflow.Concept;
            sheet.Cell(row, 4).Value = CashCutSearch.Origin(outflow);
            sheet.Cell(row, 5).Value = outflow.RegisteredBy.Name;
            sheet.Cell(row, 6).Value = outflow.Amount;
            row++;
        }
        Finish(sheet, row, 6, dateColumn: 2, firstMoney: 6, lastMoney: 6);
    }

    private static void Header(IXLWorksheet sheet, params string[] titles)
    {
        for (var i = 0; i < titles.Length; i++) sheet.Cell(1, i + 1).Value = titles[i];
        var header = sheet.Range(1, 1, 1, titles.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = Brand;
    }

    private static void Finish(IXLWorksheet sheet, int nextRow, int columns, int dateColumn, int firstMoney, int lastMoney)
    {
        if (nextRow > 2)
        {
            sheet.Range(2, dateColumn, nextRow - 1, dateColumn).Style.NumberFormat.Format = DateFormat;
            sheet.Range(2, firstMoney, nextRow - 1, lastMoney).Style.NumberFormat.Format = MoneyFormat;
            sheet.Range(1, 1, nextRow - 1, columns).SetAutoFilter();
        }
        sheet.SheetView.FreezeRows(1);
        sheet.Columns(1, columns).AdjustToContents(12d, 60d);
    }
}
