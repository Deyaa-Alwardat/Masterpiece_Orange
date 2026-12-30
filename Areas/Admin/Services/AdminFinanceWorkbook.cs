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
        NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusWorkbookBrand.Apply(workbook);
        workbook.SaveAs(stream, new SaveOptions { EvaluateFormulasBeforeSaving = true });
        return stream.ToArray();
    }
    public static byte[] BuildRecords(AdminFinancialQuery query, IReadOnlyList<string[]> records)
    {
        using var workbook = new XLWorkbook();
        var (title, sheetName) = query.Tab switch
        {
            "revenue" => ("Revenue ledger", "Revenue"),
            "invoices" => ("Company payment references", "Payment references"),
            "payouts" => ("Provider payout requests", "Payout requests"),
            _ => ("Internal balance transfers", "Balance transfers")
        };
        var revenue = query.Tab == "revenue";
        var headers = revenue
            ? new[] { "Reference", "Booking type", "Name", "Date", "Status", "Customer paid (JOD)", "NEXUS share (JOD)", "Provider share (JOD)" }
            : new[] { "Reference", "Record type", "Name", "Role", "Status", "Amount", "Currency", "Payment reference / method", "Date (UTC)", "Note" };
        var sheet = workbook.Worksheets.Add(sheetName);
        sheet.Style.Font.FontName = "Aptos";
        sheet.Style.Font.FontSize = 11;
        sheet.Style.Font.FontColor = XLColor.FromHtml("#27223A");
        var purple = XLColor.FromHtml("#6540AC");
        var light = XLColor.FromHtml("#F3EEF9");
        var titleRange = sheet.Range(1, 1, 1, headers.Length);
        titleRange.Merge();
        sheet.Cell(1, 1).Value = "NEXUS | " + title;
        titleRange.Style.Fill.BackgroundColor = purple;
        titleRange.Style.Font.FontColor = XLColor.White;
        titleRange.Style.Font.Bold = true;
        titleRange.Style.Font.FontSize = 17;
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = 32;
        var info = sheet.Range(2, 1, 2, headers.Length);
        info.Merge();
        sheet.Cell(2, 1).Value = $"Records: {records.Count:N0}  |  Status: {query.State}  |  Search: {(string.IsNullOrWhiteSpace(query.Search) ? "All" : query.Search)}";
        info.Style.Fill.BackgroundColor = light;
        info.Style.Font.FontColor = XLColor.FromHtml("#50436C");
        info.Style.Alignment.WrapText = true;
        sheet.Row(2).Height = 30;
        sheet.Range(3, 1, 3, headers.Length).Merge();
        sheet.Cell(3, 1).Value = "Generated (UTC): " + DateTime.UtcNow.ToString("dd MMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + (query.Tab == "payouts" ? "  |  Bank/CliQ/Orange Money: internal payout records only; no external transfer. PayPal: provider confirmation in Sandbox." : "  |  Financial records reflect the recorded system state. Test references are not proof of external payment.");
        sheet.Range(3, 1, 3, headers.Length).Style.Font.FontColor = XLColor.FromHtml("#656074");
        sheet.Row(3).Height = 24;
        for (var col = 1; col <= headers.Length; col++) sheet.Cell(5, col).Value = headers[col - 1];
        var head = sheet.Range(5, 1, 5, headers.Length);
        head.Style.Fill.BackgroundColor = purple;
        head.Style.Font.FontColor = XLColor.White;
        head.Style.Font.Bold = true;
        head.Style.Alignment.WrapText = true;
        head.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(5).Height = 27;
        var rowNumber = 6;
        foreach (var record in records)
        {
            for (var i = 0; i < headers.Length && i < record.Length; i++)
            {
                var cell = sheet.Cell(rowNumber, i + 1);
                var value = record[i] ?? "";
                if (query.Tab == "payouts" && i == 7) value = NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.ProviderPayoutFlow.DisplayMethod(value);
                if (query.Tab == "payouts" && i == 4 && value == "paid") value = record.Length > 7 && record[7] == "PayPal payout" ? "PayPal confirmed (Sandbox)" : "Recorded as paid";
                var numeric = revenue ? i >= 5 : i == 5;
                var date = revenue ? i == 3 : i == 8;
                if (numeric && decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount))
                {
                    cell.Value = amount;
                    cell.Style.NumberFormat.Format = "#,##0.00";
                }
                else if (date && DateTime.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day))
                {
                    cell.Value = day;
                    cell.Style.DateFormat.Format = "dd mmm yyyy";
                }
                else
                {
                    // Assign text values, never formulas from submitted references or notes.
                    cell.Value = value;
                }
            }
            var rowRange = sheet.Range(rowNumber, 1, rowNumber, headers.Length);
            if (rowNumber % 2 == 0) rowRange.Style.Fill.BackgroundColor = light;
            rowRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.Cell(rowNumber, 1).Style.Font.Bold = true;
            if (record.Length > 4)
            {
                var statusCell = sheet.Cell(rowNumber, 5);
                var status = (record[4] ?? "").ToLowerInvariant();
                if (status is "paid" or "completed" or "succeeded" or "confirmed")
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#DDF3EA");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#087F65");
                }
                else if (status is "pending" or "requested" or "approved" or "issued")
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF1D5");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#946200");
                }
                else if (status is "rejected" or "cancelled" or "failed")
                {
                    statusCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FCE4EA");
                    statusCell.Style.Font.FontColor = XLColor.FromHtml("#A62449");
                }
                statusCell.Style.Font.Bold = true;
            }
            sheet.Row(rowNumber).Height = 24;
            rowNumber++;
        }
        if (rowNumber > 6)
        {
            sheet.Range(5, 1, rowNumber - 1, headers.Length).SetAutoFilter();
            if (!revenue) sheet.Range(6, 10, rowNumber - 1, 10).Style.Alignment.WrapText = true;
        }
        var widths = revenue ? new double[] { 16, 18, 34, 16, 17, 23, 22, 23 } : new double[] { 17, 19, 31, 15, 16, 15, 13, 36, 16, 38 };
        for (var i = 0; i < widths.Length; i++) sheet.Column(i + 1).Width = widths[i];
        sheet.SheetView.FreezeRows(5);
        using var stream = new MemoryStream();
        NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusWorkbookBrand.Apply(workbook);
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
