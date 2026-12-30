using ClosedXML.Excel;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Services;

public static class ExpertReportWorkbook
{
    public static byte[] Build(ExpertReport report)
    {
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Session report");
        sheet.Style.Font.FontName = "Aptos";
        sheet.Style.Font.FontSize = 11;
        Title(1, "NEXUS | Session report");
        void Title(int row, string title)
        {
            var area = sheet.Range(row, 1, row, 6).Merge();
            sheet.Cell(row, 1).Value = title;
            area.Style.Fill.BackgroundColor = XLColor.FromHtml("#173455");
            area.Style.Font.FontColor = XLColor.White;
            area.Style.Font.Bold = true;
            sheet.Cell(row, 1).Style.Font.FontSize = 15;
            sheet.Row(row).Height = 28;
        }
        sheet.Cell("A3").Value = "Session mode";
        sheet.Range("B3:F3").Merge();
        sheet.Cell("B3").SetValue(report.SessionMode);
        sheet.Cell("A4").Value = "Payment dates (Amman)";
        sheet.Cell("B4").Value = report.From;
        sheet.Cell("C4").Value = report.Through;
        sheet.Range("B4:C4").Style.DateFormat.Format = "dd mmm yyyy";
        string[] headings = ["Session mode", "Paid sessions", "Clients paid (JOD)", "Completed share (JOD)", "Upcoming share (JOD)", "Your share (JOD)"];
        for (int col = 1; col <= headings.Length; col++) sheet.Cell(6, col).Value = headings[col-1];
        var header = sheet.Range("A6:F6");
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#E9F0F8");
        header.Style.Font.Bold = true;
        sheet.Row(6).Height = 25;
        int row = 7;
        foreach (var item in report.Rows)
        {
            sheet.Cell(row, 1).Value = item.Label; sheet.Cell(row, 2).Value = item.Count;
            sheet.Cell(row, 3).Value = item.CustomerPaid; sheet.Cell(row, 4).Value = item.Completed;
            sheet.Cell(row, 5).Value = item.Upcoming; sheet.Cell(row, 6).FormulaA1 = $"SUM(D{row}:E{row})";
            if (row % 2 == 0) sheet.Range(row, 1, row, 6).Style.Fill.BackgroundColor = XLColor.FromHtml("#F5F8FB");
            sheet.Row(row++).Height = 20;
        }
        sheet.Cell(row, 1).Value = "Total";
        for (int i = 2; i <= 6; i++)
        {
            var column = (char)('A'+i-1);
            sheet.Cell(row, i).FormulaA1 = $"SUM({column}7:{column}{row-1})";
        }
        var total = sheet.Range(row, 1, row, 6);
        total.Style.Font.Bold = true;
        total.Style.Fill.BackgroundColor = XLColor.FromHtml("#D9EBF7");
        sheet.Range(7, 3, row, 6).Style.NumberFormat.Format = "#,##0.00";
        sheet.Range(row + 2, 1, row + 2, 6).Merge();
        sheet.Cell(row + 2, 1).Value = "Paid, non-cancelled sessions only. Completed share is not your withdrawable balance.";
        sheet.Column(1).Width = 33;
        sheet.Column(2).Width = 17;
        for (int c = 3; c <= 6; c++) sheet.Column(c).Width = 25;
        sheet.SheetView.FreezeRows(6);
        using var output = new MemoryStream();
        NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusWorkbookBrand.Apply(book);
        book.SaveAs(output, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        return output.ToArray();
    }
}

