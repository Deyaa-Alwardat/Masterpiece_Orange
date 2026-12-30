using ClosedXML.Excel;
namespace NEXUS_Masterpiece_Orange.Areas.Common.Services;

/// <summary>Consistent identity on generated workbooks; no changes to the data or formulas.</summary>
public static class NexusWorkbookBrand
{
    public static void Apply(XLWorkbook workbook)
    {
        workbook.Properties.Author="NEXUS";
        workbook.Properties.Title="NEXUS | Authorised account report";
        workbook.Properties.Comments="Confidential account record; use only for the intended recipient.";
        foreach(var worksheet in workbook.Worksheets)
        {
            var last=worksheet.LastColumnUsed()?.ColumnNumber()??1;
            using var logo=NexusDocumentBrand.OpenLogo();
            worksheet.AddPicture(logo).MoveTo(worksheet.Cell(1,last)).WithSize(30,30);
            worksheet.PageSetup.Footer.Center.AddText("NEXUS | Confidential account record");
        }
    }
}
