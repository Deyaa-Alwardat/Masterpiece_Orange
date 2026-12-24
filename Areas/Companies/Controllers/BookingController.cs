using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingController(CompanyBookingService pages, WorkspaceReservationService reservations, IBookingWorkflowService bookings, ILogger<BookingController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(int? space, WorkspaceFilters filter, WorkspaceSchedule schedule, CancellationToken ct, int? unitId = null, int? people = null, string? offer=null)
    {
        try
        {
            var page = await pages.LoadAsync(UserId, Stamp, space, filter, schedule, ct);
            if (page is null) return NotFound();
            if(page.Workspace is not null && offer?.Length<=30)page.Workspace.Selection.OfferCode=offer;
            if (page.Workspace is not null && people is >= 1 and <= 100)
                page.Workspace.Selection.People = people.Value;
            if (unitId.HasValue && page.Workspace is not null)
            {
                var unit = page.Workspace.Units.SingleOrDefault(u => u.Id == unitId.Value);
                if (unit is null) return NotFound();
                if (unit.Available) page.Workspace.Selection.UnitIds = [unit.Id];
                else page.Error = "The selected desk or room is no longer available. Choose another available unit or date.";
            }
            return View(page);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-booking"), RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 128)]
    public async Task<IActionResult> Review([Bind(Prefix = "Selection")] WorkspaceSelection selection, CancellationToken ct)
    {
        try
        {
            var page = await pages.AccessAsync(UserId, Stamp, ct); if (page is null || !page.CanBook) return Forbid();
            if (!ModelState.IsValid) return await SelectionErrorAsync(selection, "Check your date, selected units and group size, then review again.", ct);
            page.Review = await reservations.ReviewAsync(UserId, Stamp, selection, ct, "company", page.CompanyId);
            page.BudgetImpact = await pages.BudgetImpactAsync(UserId, Stamp, page.Review.Request.BookingDate, page.Review.Price.Total, ct);
            if (page.BudgetImpact is null) return Forbid();
            return Request.Headers["X-Nexus-Partial"] == "company-booking" ? PartialView("_Review", page) : View(page);
        }
        catch (Exception ex) when (ex is BookingRuleException or ValidationException) { return await SelectionErrorAsync(selection, ex is BookingRuleException ? ex.Message : "Check your date, selected units and group size, then review again.", ct); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-booking"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Reserve(ReserveWorkspaceRequest form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            var page = await pages.AccessAsync(UserId, Stamp, ct); if (page is null || !page.CanBook) return Forbid();
            var quote = reservations.Read(form.QuoteToken, UserId, Stamp, "company", page.CompanyId);
            var saved = await bookings.CreateAsync(UserId, quote.Request, ct, quote.Review);
            return RedirectToAction(nameof(Receipt), new { id = saved.Id });
        }
        catch (DbUpdateConcurrencyException) { TempData["CompanyBookingError"] = "Your reservation review expired or prices changed. Check availability and review again."; }
        catch (BookingRuleException ex) { TempData["CompanyBookingError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company booking result could not be confirmed."); TempData["CompanyBookingError"] = "We could not confirm the result. Check your latest requests before sending another reservation."; }
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct)
    {
        try { var page = await pages.ReceiptAsync(UserId, Stamp, id, ct); return page is null ? NotFound() : RedirectToAction("Details","Bookings",new { id,kind="spaces" }); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private async Task<IActionResult> SelectionErrorAsync(WorkspaceSelection selection, string error, CancellationToken ct)
    {
        Response.StatusCode = 422;
        if (Request.Headers["X-Nexus-Partial"] == "company-booking") return PartialView("_Review", new CompanyBookingPage { Error = error });
        try
        {
            var page = await pages.LoadAsync(UserId, Stamp, selection.SpaceId, new WorkspaceFilters { Date = selection.BookingDate }, new WorkspaceSchedule { Date = selection.BookingDate, DurationType = selection.DurationType, StartTime = selection.StartTime, EndTime = selection.EndTime }, ct);
            if (page is null) return NotFound();
            if (page.Workspace is not null) page.Workspace.Selection = selection;
            page.Error = error; return View("Index", page);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company booking unavailable."); Response.StatusCode = 503;
        var page = new CompanyBookingPage { Error = "Workspaces are temporarily unavailable. Please try again." };
        return Request.Headers["X-Nexus-Partial"] == "company-booking" ? PartialView("_Review", page) : View("Index", page);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
