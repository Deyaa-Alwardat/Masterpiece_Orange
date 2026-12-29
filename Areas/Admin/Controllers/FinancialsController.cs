using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FinancialsController(AdminFinancialService finance, ILogger<FinancialsController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(AdminFinancialQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            if(Request.Query["download"]=="pdf")
            {
                if(!int.TryParse(Request.Query["invoiceId"],out var invoiceId)||invoiceId<=0)return BadRequest();
                var pdf=await finance.InvoicePdfAsync(Actor,Stamp,invoiceId,ct);
                return pdf is null?NotFound():File(pdf,"application/pdf",$"NEXUS-Invoice-{invoiceId}.pdf");
            }
            return View(await finance.ListAsync(Actor, Stamp, query, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Report(int days = 30, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || days is not (7 or 30 or 90)) return BadRequest();
        try { return View(await finance.ReportAsync(Actor, Stamp, days, true, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet, EnableRateLimiting("admin-finance-export")]
    public async Task<IActionResult> ReportCsv(int days = 30, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || days is not (7 or 30 or 90)) return BadRequest();
        try
        {
            var page = await finance.ReportAsync(Actor, Stamp, days, false, ct);
            var report = page.Report!;
            var csv = new System.Text.StringBuilder("Period start (Amman),Period end (Amman),Booking flow,Paid count,Customer paid JOD,Provider share JOD,NEXUS share JOD\r\n");
            foreach (var row in report.Cycles)
                csv.Append(System.FormattableString.Invariant($"{report.From:yyyy-MM-dd},{report.Through:yyyy-MM-dd},{row.Label},{row.Count},{row.Gross:0.00},{row.Provider:0.00},{row.Platform:0.00}\r\n"));
            var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(bytes, "text/csv; charset=utf-8", "nexus-admin-bookings-revenue.csv");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet, EnableRateLimiting("admin-finance-export")]
    public async Task<IActionResult> ReportExcel(int days = 30, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || days is not (7 or 30 or 90)) return BadRequest();
        try
        {
            var page = await finance.ReportAsync(Actor, Stamp, days, false, ct);
            var report = page.Report!;
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(AdminFinanceWorkbook.Build(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXUS-Bookings-{report.Through:yyyy-MM-dd}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "payouts", bool partial = false, CancellationToken ct = default)
    {
        if (id <= 0 || kind is not ("payouts" or "topups" or "invoices")) return BadRequest();
        try
        {
            var page=await finance.DetailsAsync(Actor,Stamp,id,kind,ct);
            if(page is null)return NotFound();
            if(Request.Query["download"]=="pdf")
            {
                if(page.Record is not {} item)return NotFound();
                if(kind=="invoices"&&item.InvoiceId is int invoiceId)
                {
                    var invoice=await finance.InvoicePdfAsync(Actor,Stamp,invoiceId,ct);
                    return invoice is null?NotFound():File(invoice,"application/pdf",$"NEXUS-Invoice-{invoiceId}.pdf");
                }
                var title=kind=="payouts"?"Payout record":"Wallet credit record";
                var facts=new List<(string Label,string Value)>{("Record",item.DisplayReference),("Account role",item.Role),("Requested",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(item.CreatedAt))};
                if(item.ResolvedAt.HasValue)facts.Add(("Resolved",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(item.ResolvedAt)));
                if(kind=="payouts")facts.Add(("Method",item.Reference??"Not recorded"));
                var bytes=NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create(title,item.DisplayReference,item.Name,item.Status,facts,new List<(string Label,decimal Amount)>{(title,item.Amount)},item.Amount,item.Currency,"Administrative ledger record. Status reflects the saved record, not independent evidence of a bank transfer.");
                return File(bytes,"application/pdf",$"NEXUS-{item.DisplayReference}.pdf");
            }
            return partial?PartialView("_Details",page):View(page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpGet, EnableRateLimiting("admin-finance-export")]
    public async Task<IActionResult> ExportExcel(AdminFinancialQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid || query.Tab is not ("revenue" or "payouts" or "invoices" or "topups")) return BadRequest();
        try
        {
            var rows = await finance.ExportAsync(Actor, Stamp, query, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(AdminFinanceWorkbook.BuildRecords(query, rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"NEXUS-{query.Tab}-{DateTime.UtcNow:yyyy-MM-dd}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet, EnableRateLimiting("admin-finance-export")]
    public async Task<IActionResult> Export(AdminFinancialQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            var rows = await finance.ExportAsync(Actor, Stamp, query, ct);
            var headers = query.Tab == "revenue" ? new[] { "Reference", "Kind", "Name", "Date", "Status", "Gross JOD", "Platform JOD", "Provider JOD" } : new[] { "Reference", "Kind", "Name", "Role", "Status", "Amount", "Currency", "Transfer reference", "Date UTC", "Note" };
            static string Cell(string value)
            {
                // CSV quoting alone does not prevent spreadsheet formula execution.
                if (value.TrimStart() is { Length: > 0 } text && "=+-@".Contains(text[0])) value = "'" + value;
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            var csv = string.Join(",", headers.Select(Cell)) + "\r\n" + string.Join("\r\n", rows.Select(row => string.Join(",", row.Select(Cell))));
            var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(bytes, "text/csv; charset=utf-8", "nexus-" + query.Tab + ".csv");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-financials"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Review(ReviewAdminFinance form, bool partial = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return Failure("Choose a decision and enter a rejection reason of 5–200 characters when declining.", 422, partial);
        try { var page = await finance.ReviewAsync(Actor, Stamp, form, ct); return partial ? PartialView("_Details", page) : View("Details", page); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This financial record changed or the review expired. Reopen the latest details.", 409, partial); }
        catch (ValidationException) { return Failure("Check the review note and decision before trying again.", 422, partial); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422, partial); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-financials"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Confirm(ConfirmAdminOperation form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await finance.ConfirmAsync(Actor, Stamp, form.Token, ct); TempData["FinanceNotice"] = "The financial decision was saved and the account was notified in the platform."; return RedirectToAction(nameof(Index)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This financial record changed or the review expired. Reopen the latest details.", 409); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (InvalidOperationException) { return Failure("The financial record is no longer eligible. Reopen its latest details.", 409); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private IActionResult Failure(string message, int status, bool partial = false)
    { Response.StatusCode = status; var page = new AdminFinancialPage { Error = message }; return partial ? PartialView("_Details", page) : View("Details", page); }
    private IActionResult Unavailable(Exception ex, bool partial = false)
    { logger.LogWarning(ex, "Financial review unavailable."); return Failure("Financial data is temporarily unavailable. Refresh the latest request before trying again.", 503, partial); }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
