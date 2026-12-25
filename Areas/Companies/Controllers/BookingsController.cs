using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingsController(CompanyBookingsService pages, IBookingWorkflowService bookings, ConsultationWorkflowService sessions, ILogger<BookingsController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(MemberBookingsQuery filter, CancellationToken ct)
    {
        try { var page = await pages.ListAsync(UserId, Stamp, filter, ct); return page is null ? NotFound() : View(page); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "spaces", bool partial = false, CancellationToken ct = default)
    {
        try { var page = await pages.DetailsAsync(UserId, Stamp, id, kind, ct); if (page is null) return NotFound(); return partial ? PartialView("_Details", page) : View(page); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-booking"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Cancel(ConfirmCompanyCancellation form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            var review = pages.Read(form, UserId, Stamp);
            var changed = form.Kind == "spaces" ? await bookings.CancelAsync(form.Id, UserId, false, false, ct, review) : await sessions.CancelAsync(form.Id, UserId, "company", ct, review);
            if (!changed) throw new DbUpdateConcurrencyException();
            TempData["CompanyReservationsMessage"] = "Reservation cancelled. Any unpaid invoice was updated; no personal wallet was charged.";
        }
        catch (DbUpdateConcurrencyException) { TempData["CompanyReservationsError"] = "This reservation changed or the confirmation expired. Review its latest details."; }
        catch (BookingRuleException ex) { TempData["CompanyReservationsError"] = ex.Message; }
        catch (ConsultationRuleException ex) { TempData["CompanyReservationsError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company cancellation result was not confirmed."); TempData["CompanyReservationsError"] = "We could not confirm the result. Reload the reservation before trying again."; }
        return RedirectToAction(nameof(Details), new { id = form.Id, kind = form.Kind });
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-booking"), RequestSizeLimit(4096)]
    public async Task<IActionResult> RecoverNoShow(int id, DateOnly? date, TimeOnly? start, CancellationToken ct)
    {
        if (id < 1 || !ModelState.IsValid || !date.HasValue) return BadRequest();
        try
        {
            if (!await bookings.RecoverNoShowAsync(id, UserId, Stamp, date.Value, start, ct)) return NotFound();
            TempData["CompanyReservationsMessage"] = "Replacement booking confirmed. Your original company payment covers it with no extra charge.";
        }
        catch (BookingRuleException ex) { TempData["CompanyReservationsError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Company no-show recovery could not be confirmed.");
            TempData["CompanyReservationsError"] = "The replacement could not be confirmed. Refresh this reservation before retrying.";
        }
        return RedirectToAction(nameof(Details), new { id, kind = "spaces" });
    }
    [HttpGet, EnableRateLimiting("member-booking-export")]
    public async Task<IActionResult> Export(MemberBookingsQuery filter, CancellationToken ct)
    {
        try
        {
            var rows = await pages.ExportAsync(UserId, Stamp, filter, ct);
            var csv = new StringBuilder("Reference,Name,Location,Booked by,Date,Status,Payment,Total JOD\r\n");
            foreach (var row in rows) csv.AppendLine(string.Join(',', new[] { row.Reference, row.Name, row.Location, row.BookedBy, row.Date.ToString("yyyy-MM-dd"), row.StatusLabel, row.PaymentLabel, CompanyDashboardPage.Money(row.Total) }.Select(Cell)));
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray(), "text/csv; charset=utf-8", "NEXUS-team-bookings.csv");
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private static string Cell(string value) { if (value.TrimStart().StartsWith('=') || value.TrimStart().StartsWith('+') || value.TrimStart().StartsWith('-') || value.TrimStart().StartsWith('@') || value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n')) value = "'" + value; return "\"" + value.Replace("\"", "\"\"") + "\""; }
    private IActionResult Unavailable(Exception ex, bool partial = false) { logger.LogWarning(ex, "Team bookings unavailable."); Response.StatusCode = 503; var page = new CompanyBookingsPage { Error = "Team bookings are temporarily unavailable. Please try again." }; return partial ? PartialView("_Details", page) : View("Index", page); }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
