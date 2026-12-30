using ClosedXML.Excel;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Services;

public static class MemberBookingsWorkbook
{
    public static byte[] Build(IReadOnlyList<MemberBookingItem> rows, MemberBookingsQuery query)
    {
        using var workbook = new XLWorkbook();
        var summary = workbook.Worksheets.Add("Summary");
        var sheet = workbook.Worksheets.Add("Activity");
        foreach (var ws in workbook.Worksheets) { ws.Style.Font.FontName = "Aptos"; ws.Style.Font.FontSize = 11; }
        const int columns = 10;
        var brand = XLColor.FromHtml("#173455");
        var headerFill = XLColor.FromHtml("#E7F0F7");
        var tint = XLColor.FromHtml("#F5F8FB");
        var summaryTitle = summary.Range(1,1,1,4).Merge();
        summary.Cell(1,1).Value = "NEXUS | My reservations";
        summaryTitle.Style.Font.FontColor = XLColor.White;
        summaryTitle.Style.Fill.BackgroundColor = brand;
        summary.Cell(1,1).Style.Font.Bold = true;
        summary.Cell(1,1).Style.Font.FontSize = 15;
        summary.Row(1).Height = 28;
        summary.Cell(3,1).Value = "Reservation type";
        summary.Cell(3,2).SetValue(query.Tab == "spaces" ? "Workspace bookings" : "Expert sessions");
        summary.Cell(4,1).Value = "Period"; summary.Cell(4,2).SetValue(query.Group);
        summary.Cell(5,1).Value = "Status"; summary.Cell(5,2).SetValue(string.IsNullOrWhiteSpace(query.Status) ? "All statuses" : query.Status);
        summary.Cell(6,1).Value = "Search"; summary.Cell(6,2).SetValue(string.IsNullOrWhiteSpace(query.Q) ? "All" : query.Q);
        summary.Cell(8,1).Value = "Reservations exported"; summary.Cell(8,2).Value = rows.Count;
        summary.Range(8,1,8,2).Style.Font.Bold = true; summary.Range(8,1,8,2).Style.Fill.BackgroundColor = headerFill;
        summary.Range(10,1,10,4).Merge(); summary.Cell(10,1).Value = "Up to 500 matching reservations. All times use Amman time.";
        summary.Column(1).Width = 37; summary.Columns(2,4).Width = 21; summary.Column(2).Width = 36;
        var title = sheet.Range(1, 1, 1, columns).Merge();
        sheet.Cell(1, 1).Value = "Reservation activity";
        title.Style.Font.Bold = true;
        title.Style.Font.FontSize = 15;
        title.Style.Font.FontColor = XLColor.White;
        title.Style.Fill.BackgroundColor = brand;
        title.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        sheet.Row(1).Height = 28;
        sheet.Range(2, 1, 2, columns).Merge();
        sheet.Cell(2, 1).SetValue($"Reservation type: {(query.Tab == "spaces" ? "Workspace bookings" : "Expert sessions")} | Period: {query.Group} | Exported: {rows.Count} (up to 500)");
        sheet.Row(2).Height = 23;
        sheet.Range(3, 1, 3, columns).Merge();
        sheet.Cell(3, 1).SetValue($"Status: {(string.IsNullOrWhiteSpace(query.Status) ? "All statuses" : query.Status)} | Search: {(string.IsNullOrWhiteSpace(query.Q) ? "All" : query.Q)} | Times: Amman");
        sheet.Row(3).Height = 23;
        sheet.Range(2, 1, 3, columns).Style.Fill.BackgroundColor = XLColor.White;
        string[] headers = ["Reference", "Reservation type", "Name", "Location", "Date", "Start", "End", "Status", "Payment", "Total (JOD)"];
        for (int i = 0; i < headers.Length; i++) sheet.Cell(5, i + 1).SetValue(headers[i]);
        var header = sheet.Range(5, 1, 5, columns);
        header.Style.Fill.BackgroundColor = headerFill;
        header.Style.Font.Bold = true;
        sheet.Row(5).Height = 23;
        int at = 6;
        foreach (var row in rows)
        {
            sheet.Cell(at, 1).SetValue(row.Reference);
            sheet.Cell(at, 2).SetValue(row.Kind == "spaces" ? "Workspace" : "Expert session");
            sheet.Cell(at, 3).SetValue(row.Name);
            sheet.Cell(at, 4).SetValue(string.Join(" · ", new[] { row.Location, row.City }.Where(s => !string.IsNullOrWhiteSpace(s))));
            sheet.Cell(at, 5).Value = row.Date.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(at, 5).Style.DateFormat.Format = "dd mmm yyyy";
            if (row.Duration == "daily") sheet.Cell(at, 6).SetValue("Full day");
            else if (row.StartTime is TimeOnly start)
            {
                sheet.Cell(at, 6).Value = start.ToTimeSpan();
                sheet.Cell(at, 6).Style.NumberFormat.Format = "hh:mm";
                var end = row.Kind == "sessions" ? start.AddHours(1) : row.EndTime;
                if (end is TimeOnly finish)
                {
                    sheet.Cell(at, 7).Value = finish.ToTimeSpan();
                    sheet.Cell(at, 7).Style.NumberFormat.Format = "hh:mm";
                }
            }
            sheet.Cell(at, 8).SetValue(row.StatusLabel);
            sheet.Cell(at, 9).SetValue(row.PaymentLabel);
            sheet.Cell(at, 10).Value = row.Total;
            sheet.Cell(at, 10).Style.NumberFormat.Format = "#,##0.00";
            if (at % 2 == 0) sheet.Range(at, 1, at, columns).Style.Fill.BackgroundColor = tint;
            sheet.Row(at).Height = 20;
            at++;
        }
        if (rows.Count > 0) sheet.Range(5, 1, at - 1, columns).SetAutoFilter();
        else
        {
            sheet.Range(6, 1, 6, columns).Merge();
            sheet.Cell(6, 1).Value = "No reservations match your current filters.";
            sheet.Cell(6, 1).Style.Font.FontColor = XLColor.FromHtml("#676173");
            sheet.Row(6).Height = 25;
        }
        double[] widths = [16, 22, 34, 40, 18, 14, 14, 25, 26, 18];
        for (int i = 0; i < widths.Length; i++) sheet.Column(i + 1).Width = widths[i];
        sheet.SheetView.FreezeRows(5);
        using var stream = new MemoryStream();
        NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusWorkbookBrand.Apply(workbook);
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
