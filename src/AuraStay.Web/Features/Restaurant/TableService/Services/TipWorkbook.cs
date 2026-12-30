using AuraStay.Web.Features.Restaurant.TableService.Models;
using ClosedXML.Excel;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Las propinas de un periodo como libro de Excel: resumen, cuentas y repartos.</summary>
public static class TipWorkbook
{
    private static readonly XLColor Brand = XLColor.FromArgb(15, 118, 110);
    private const string MoneyFormat = "$#,##0.00";
    private const string DayFormat = "dd/mm/yyyy";
    private const string MomentFormat = "dd/mm/yyyy hh:mm";

    public static byte[] Build(TipRange range, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(clock);

        using var workbook = new XLWorkbook();
        Summary(workbook, range);
        Lines(workbook, range, clock);
        Payouts(workbook, range, clock);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void Summary(XLWorkbook workbook, TipRange range)
    {
        var sheet = workbook.Worksheets.Add("Resumen");
        Header(sheet, "Concepto", "Valor");
        sheet.Cell(2, 1).Value = "Desde";
        sheet.Cell(2, 2).Value = range.From.ToDateTime(TimeOnly.MinValue);
        sheet.Cell(3, 1).Value = "Hasta";
        sheet.Cell(3, 2).Value = range.To.ToDateTime(TimeOnly.MinValue);
        sheet.Range(2, 2, 3, 2).Style.NumberFormat.Format = DayFormat;

        (string Label, decimal Amount)[] totals =
        [
            ("Propinas", range.Pool), ("Terminal", range.Card), ("Efectivo", range.Cash), ("Repartido", range.PaidOut)
        ];
        var row = 4;
        foreach (var (label, amount) in totals)
        {
            sheet.Cell(row, 1).Value = label;
            sheet.Cell(row, 2).Value = amount;
            row++;
        }
        sheet.Range(4, 2, row - 1, 2).Style.NumberFormat.Format = MoneyFormat;
        sheet.Columns(1, 2).AdjustToContents(14d, 40d);
    }

    private static void Lines(XLWorkbook workbook, TipRange range, TimeProvider clock)
    {
        var sheet = workbook.Worksheets.Add("Cuentas");
        Header(sheet, "Fecha", "Mesa", "Cuenta", "Cobró", "Terminal", "Efectivo", "Total");
        var row = 2;
        foreach (var line in range.Lines)
        {
            sheet.Cell(row, 1).Value = TableServiceText.Local(line.ClosedAtUtc, clock);
            sheet.Cell(row, 2).Value = line.Table;
            sheet.Cell(row, 3).Value = line.Code;
            sheet.Cell(row, 4).Value = line.ServedByName;
            sheet.Cell(row, 5).Value = line.Card;
            sheet.Cell(row, 6).Value = line.Cash;
            sheet.Cell(row, 7).Value = line.Card + line.Cash;
            row++;
        }
        Finish(sheet, row, columns: 7, firstMoney: 5);
    }

    private static void Payouts(XLWorkbook workbook, TipRange range, TimeProvider clock)
    {
        var sheet = workbook.Worksheets.Add("Repartos");
        Header(sheet, "Fecha", "Método", "Persona", "Importe");
        var row = 2;
        foreach (var (payout, share) in range.Payouts.SelectMany(p => p.Shares.Select(s => (p, s))))
        {
            sheet.Cell(row, 1).Value = TableServiceText.Local(payout.CreatedAtUtc, clock);
            sheet.Cell(row, 2).Value = TableServiceText.Method(payout.Method);
            sheet.Cell(row, 3).Value = share.Name;
            sheet.Cell(row, 4).Value = share.Amount;
            row++;
        }
        Finish(sheet, row, columns: 4, firstMoney: 4);
    }

    private static void Header(IXLWorksheet sheet, params string[] titles)
    {
        for (var i = 0; i < titles.Length; i++) sheet.Cell(1, i + 1).Value = titles[i];
        var header = sheet.Range(1, 1, 1, titles.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = Brand;
        sheet.SheetView.FreezeRows(1);
    }

    private static void Finish(IXLWorksheet sheet, int nextRow, int columns, int firstMoney)
    {
        if (nextRow > 2)
        {
            sheet.Range(2, 1, nextRow - 1, 1).Style.NumberFormat.Format = MomentFormat;
            sheet.Range(2, firstMoney, nextRow - 1, columns).Style.NumberFormat.Format = MoneyFormat;
            sheet.Range(1, 1, nextRow - 1, columns).SetAutoFilter();
        }
        sheet.Columns(1, columns).AdjustToContents(12d, 60d);
    }
}
