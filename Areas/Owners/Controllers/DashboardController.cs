using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(OwnerDashboardService pages, IBookingWorkflowService bookings,
    ILogger<DashboardController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try { return View(await pages.LoadAsync(UserId, ct)); }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Owner dashboard unavailable.");
            Response.StatusCode = 503;
            return View(new OwnerDashboardPage { LoadError = "Your dashboard is temporarily unavailable. Please try again in a moment." });
        }
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(4096), EnableRateLimiting("owner-decisions")]
    public async Task<IActionResult> Decide(OwnerDecisionRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        byte[] version;
        try { version = Convert.FromBase64String(request.Version); }
        catch (FormatException) { return BadRequest(); }
        if (version.Length != 8) return BadRequest();
        try
        {
            var changed = request.Decision == "approve"
                ? await bookings.ApproveAsync(request.Id, UserId, false, ct, version)
                : await bookings.DeclineAsync(request.Id, UserId, false, ct, version);
            if (changed is null) TempData["OwnerError"] = "This request is unavailable or has already changed. Refresh and try again.";
            else TempData["OwnerMessage"] = request.Decision == "approve"
                ? "Request approved. Awaiting customer payment." : "Request declined. The customer has been notified.";
        }
        catch (DbUpdateConcurrencyException) { TempData["OwnerError"] = "This request changed. Review the latest details before confirming again."; }
        catch (BookingRuleException ex) { TempData["OwnerError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Owner booking decision could not complete.");
            TempData["OwnerError"] = "We could not confirm the result. Refresh your requests before trying again.";
        }
        return RedirectToAction(nameof(Index));
    }

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
