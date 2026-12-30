using ClosedXML.Excel;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

public sealed record BuyerReportKind(string Key, int Count, decimal Paid, decimal Unpaid)
{
    public string Label => Key=="spaces"?"Workspace bookings":"Expert sessions";
}
public sealed record BuyerReportLine(string Reference,string Kind,DateOnly Date,string Item,string Status,string Payment,decimal Total,string? Representative=null);

public static class BuyerReportWorkbook
{
    public static byte[] Build(string title, DateOnly from, DateOnly through, IReadOnlyList<BuyerReportKind> totals,
        IReadOnlyList<BuyerReportLine> activity, bool includeRepresentative, bool truncated)
    {
        using var book=new XLWorkbook();
        var summary=book.Worksheets.Add("Summary");
        var detail=book.Worksheets.Add("Activity");
        foreach(var sheet in book.Worksheets) {sheet.Style.Font.FontName="Aptos"; sheet.Style.Font.FontSize=11;}
        void RowStyle(IXLWorksheet sheet,int row,int columns,bool header)
        {
            var range=sheet.Range(row,1,row,columns);
            if(header){range.Style.Font.Bold=true;range.Style.Fill.BackgroundColor=XLColor.FromHtml("#E7F0F7");sheet.Row(row).Height=23;}
            else if(row%2==0) range.Style.Fill.BackgroundColor=XLColor.FromHtml("#F5F8FB");
        }
        void Title(IXLWorksheet sheet,string text,int columns)
        {
            var row=sheet.Range(1,1,1,columns).Merge();
            sheet.Cell(1,1).Value=text;row.Style.Font.FontColor=XLColor.White;row.Style.Fill.BackgroundColor=XLColor.FromHtml("#173455");
            sheet.Cell(1,1).Style.Font.Bold=true;sheet.Cell(1,1).Style.Font.FontSize=15;sheet.Row(1).Height=28;
        }
        void Headers(IXLWorksheet sheet,int row,string[] header)
        {
            for(int i=0;i<header.Length;i++)sheet.Cell(row,i+1).Value=header[i];
            RowStyle(sheet,row,header.Length,true);
        }
        Title(summary,title,4);
        summary.Cell(3,1).Value="Service dates (Amman)";
        summary.Cell(3,2).Value=from.ToDateTime(TimeOnly.MinValue);summary.Cell(3,3).Value=through.ToDateTime(TimeOnly.MinValue);
        summary.Range("B3:C3").Style.DateFormat.Format="dd mmm yyyy";
        Headers(summary,5,["Reservation type","Reservations","Paid (JOD)","Not paid (JOD)"]);
        var rn=6;
        foreach(var row in totals)
        {
            summary.Cell(rn,1).Value=row.Label;summary.Cell(rn,2).Value=row.Count;summary.Cell(rn,3).Value=row.Paid;summary.Cell(rn,4).Value=row.Unpaid;
            RowStyle(summary,rn++,4,false);
        }
        summary.Cell(rn,1).Value="Total";
        for(int i=2;i<=4;i++){var letter=(char)('A'+i-1);summary.Cell(rn,i).FormulaA1=rn>6?$"SUM({letter}6:{letter}{rn-1})":"0";}
        RowStyle(summary,rn,4,true);summary.Range(6,3,rn,4).Style.NumberFormat.Format="#,##0.00";
        summary.Range(rn+2,1,rn+2,4).Merge();summary.Cell(rn+2,1).Value="By service date; unpaid balances are not money spent.";
        summary.Column(1).Width=37;summary.Columns(2,4).Width=21;summary.SheetView.FreezeRows(5);
        var headings=includeRepresentative?new[]{"Reference","Type","Service date","Item","Status","Payment","Total (JOD)","Representative"}:
            ["Reference","Type","Service date","Item","Status","Payment","Total (JOD)"];
        Title(detail,"Reservation activity",headings.Length);
        if(truncated) {detail.Range(2,1,2,headings.Length).Merge();detail.Cell(2,1).Value="Activity shows the 500 most recent matches; summary totals include all matches.";}
        Headers(detail,4,headings);int at=5;
        foreach(var row in activity)
        {
            detail.Cell(at,1).SetValue(row.Reference);detail.Cell(at,2).SetValue(row.Kind=="spaces"?"Workspace":"Expert session");
            detail.Cell(at,3).Value=row.Date.ToDateTime(TimeOnly.MinValue);detail.Cell(at,4).SetValue(row.Item);
            detail.Cell(at,5).SetValue(row.Status);detail.Cell(at,6).SetValue(row.Payment);detail.Cell(at,7).Value=row.Total;
            if(includeRepresentative)detail.Cell(at,8).SetValue(row.Representative??"");
            RowStyle(detail,at++,headings.Length,false);
        }
        if(at>5){detail.Range(5,3,at-1,3).Style.DateFormat.Format="dd mmm yyyy";detail.Range(5,7,at-1,7).Style.NumberFormat.Format="#,##0.00";detail.Range(4,1,at-1,headings.Length).SetAutoFilter();}
        detail.Columns(1,headings.Length).Width=20;detail.Column(4).Width=38;
        if(includeRepresentative)detail.Column(8).Width=27;
        detail.SheetView.FreezeRows(4);
        using var bytes=new MemoryStream();
        NexusWorkbookBrand.Apply(book);
        book.SaveAs(bytes,new SaveOptions{EvaluateFormulasBeforeSaving=true});
        return bytes.ToArray();
    }
}

