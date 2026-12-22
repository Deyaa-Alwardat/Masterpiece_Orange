using ClosedXML.Excel;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

internal static class AdminFinanceWorkbook
{
    public static byte[] Build(AdminFinanceReport report)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Bookings and revenue");
        sheet.Style.Font.FontName = "Aptos";
        sheet.Style.Font.FontSize = 11;
        sheet.Range("A1:E1").Merge();
        sheet.Cell("A1").Value = "NEXUS | Bookings and revenue";
        sheet.Range("A1:E1").Style.Fill.BackgroundColor = XLColor.FromHtml("#173455");
        sheet.Range("A1:E1").Style.Font.FontColor = XLColor.White;
        sheet.Cell("A1").Style.Font.Bold = true;
        sheet.Cell("A1").Style.Font.FontSize = 16;
        sheet.Row(1).Height = 28;

        sheet.Cell("A3").Value = "Payment period (Amman)";
        sheet.Cell("B3").Value = report.From;
        sheet.Cell("C3").Value = report.Through;
        sheet.Range("B3:C3").Style.DateFormat.Format = "dd mmm yyyy";
        sheet.Range("A3:E3").Style.Font.FontColor = XLColor.FromHtml("#526579");

        var headers = new[] { "Booking type", "Paid count", "Customers paid (JOD)", "Provider share (JOD)", "NEXUS share (JOD)" };
        for (var col = 1; col <= headers.Length; col++) sheet.Cell(5, col).Value = headers[col - 1];
        var header = sheet.Range("A5:E5");
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E9F0F8");
        header.Style.Font.Bold = true;
        sheet.Row(5).Height = 23;

        var row = 6;
        foreach (var item in report.Cycles)
        {
            sheet.Cell(row, 1).Value = item.Label;
            sheet.Cell(row, 2).Value = item.Count;
            sheet.Cell(row, 3).Value = item.Gross;
            sheet.Cell(row, 4).Value = item.Provider;
            sheet.Cell(row, 5).Value = item.Platform;
            if (row % 2 == 0) sheet.Range(row, 1, row, 5).Style.Fill.BackgroundColor = XLColor.FromHtml("#F5F8FB");
            sheet.Row(row).Height = 20;
            row++;
        }
        sheet.Cell(row, 1).Value = "Total";
        for (var col = 2; col <= 5; col++)
        {
            var letter = (char)('A' + col - 1);
            sheet.Cell(row, col).FormulaA1 = $"SUM({letter}6:{letter}{row - 1})";
        }
        var totals = sheet.Range(row, 1, row, 5);
        totals.Style.Font.Bold = true;
        totals.Style.Fill.BackgroundColor = XLColor.FromHtml("#D9EBF7");
        sheet.Row(row).Height = 22;
        sheet.Range(6, 3, row, 5).Style.NumberFormat.Format = "#,##0.00";

        sheet.Range(row + 2, 1, row + 2, 5).Merge();
        sheet.Cell(row + 2, 1).Value = "Paid, non-cancelled bookings and sessions only. NEXUS share is before expenses.";
        sheet.Cell(row + 2, 1).Style.Font.FontColor = XLColor.FromHtml("#526579");
        sheet.Column(1).Width = 36;
        sheet.Column(2).Width = 16;
        for (var col = 3; col <= 5; col++) sheet.Column(col).Width = 24;
        sheet.SheetView.FreezeRows(5);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        return stream.ToArray();
    }
}
