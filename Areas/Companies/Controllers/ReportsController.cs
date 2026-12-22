using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(CompanyReportsService reports, ILogger<ReportsController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet, EnableRateLimiting("company-reports")]
    public async Task<IActionResult> Index(CompanyReportsQuery filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Choose a valid report period and page number.");
        try
        {
            var page = await reports.LoadAsync(Actor, Stamp, filter, ct);
            return page is null ? Forbid() : View(page);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> Export(CompanyReportsQuery filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Choose a valid report period.");
        try
        {
            var export = await reports.ExportAsync(Actor, Stamp, filter, ct);
            if (export is null) return Forbid();
            var csv = new StringBuilder("Reference,Type,Service date,Item,Representative,Status,Payment,Units,Reservation value JOD\r\n");
            foreach (var row in export.Rows)
                csv.Append(string.Join(',', new[]
                {
                    row.Reference, row.Kind == "spaces" ? "Workspace" : "Expert session", row.Date.ToString("yyyy-MM-dd"),
                    row.Name, row.Representative, row.StatusLabel, row.PaymentLabel,
                    row.Units.ToString(CultureInfo.InvariantCulture), row.Total.ToString("0.00", CultureInfo.InvariantCulture)
                }.Select(Cell))).Append("\r\n");
            Response.Headers["X-NEXUS-Export-Truncated"] = export.Truncated ? "true" : "false";
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(),
                "text/csv; charset=utf-8", "NEXUS-company-report.csv");
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> Excel(CompanyReportsQuery filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Choose a valid report period.");
        try
        {
            var page = await reports.LoadAsync(Actor, Stamp, filter, ct);
            if(page?.Account.CanBook != true) return Forbid();
            var export = await reports.ExportAsync(Actor, Stamp, filter, ct);
            if(export is null) return Forbid();
            var rows=export.Rows.Select(r=>new NEXUS_Masterpiece_Orange.Areas.Common.Services.BuyerReportLine(
                r.Reference,r.Kind,r.Date,r.Name,r.StatusLabel,r.PaymentLabel,r.Total,r.Representative)).ToArray();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(NEXUS_Masterpiece_Orange.Areas.Common.Services.BuyerReportWorkbook.Build("NEXUS | Company booking report",page.From,page.To,page.Breakdown,rows,true,export.Truncated),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",$"NEXUS-Company-Report-{page.To:yyyy-MM-dd}.xlsx");
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    // Quote every cell, and neutralize formulas even when preceded by whitespace or formatting marks.
    private static string Cell(string value)
    {
        var index = 0;
        while (index < value.Length && (char.IsWhiteSpace(value[index]) || char.GetUnicodeCategory(value[index]) == UnicodeCategory.Format)) index++;
        if (index < value.Length && "=+-@".Contains(value[index]) || value.Length > 0 && char.IsControl(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company report unavailable.");
        Response.StatusCode = 503;
        return View("Index", new CompanyReportsPage { Error = "Reports are temporarily unavailable. Please try again." });
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
