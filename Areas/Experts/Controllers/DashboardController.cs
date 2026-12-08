using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"), Authorize(Roles = "expert")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(ExpertDashboardService pages, ConsultationWorkflowService sessions,
    ILogger<DashboardController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try { return View(await pages.LoadAsync(UserId, ct)); }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Expert dashboard unavailable.");
            Response.StatusCode = 503;
            return View(new ExpertDashboardPage { LoadError = "Your dashboard is temporarily unavailable. Please try again in a moment." });
        }
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(4096), EnableRateLimiting("expert-decisions")]
    public async Task<IActionResult> Decide(ExpertDecisionRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        byte[] version;
        try { version = Convert.FromBase64String(request.Version); }
        catch (FormatException) { return BadRequest(); }
        if (version.Length != 8) return BadRequest();
        try
        {
            var changed = await sessions.DecideAsync(request.Id, UserId, false, request.Decision == "approve", ct, version);
            if (changed is null) TempData["ExpertError"] = "This request is unavailable or has already changed. Refresh and try again.";
            else TempData["ExpertMessage"] = request.Decision == "approve"
                ? "Request approved. Awaiting member payment." : "Request declined. The member has been notified.";
        }
        catch (DbUpdateConcurrencyException) { TempData["ExpertError"] = "This request changed. Review the latest details before confirming again."; }
        catch (ConsultationRuleException ex) { TempData["ExpertError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Expert session decision could not complete.");
            TempData["ExpertError"] = "We could not confirm the result. Refresh your requests before trying again.";
        }
        return RedirectToAction(nameof(Index));
    }

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
