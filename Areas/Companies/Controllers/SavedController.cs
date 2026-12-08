using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SavedController(CompanySavedService pages, SavedItemsService saved, ILogger<SavedController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private bool Partial => Request.Headers["X-Nexus-Partial"] == "company-saved";

    [HttpGet]
    public async Task<IActionResult> Index(string kind = "spaces", string? q = null, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { var model = await pages.LoadAsync(Actor, Stamp, kind, q, page, ct); return model is null ? Forbid() : View(model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Browse(string kind = "spaces", string? q = null, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { var model = await pages.BrowseAsync(Actor, Stamp, kind, q, page, ct); if (model is null) return Forbid(); return Partial ? PartialView("_Picker", model) : View(model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, picker: true); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(string kind, int id, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { var model = await pages.DetailsAsync(Actor, Stamp, kind, id, ct); if (model is null) return NotFound(); return Partial ? PartialView("_Details", model) : View(model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, picker: true); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-saved"), RequestSizeLimit(4096), RequestFormLimits(ValueCountLimit = 12)]
    public async Task<IActionResult> Save(string kind, int id, CancellationToken ct)
    {
        if (!ModelState.IsValid || id < 1 || !SavedItemsService.ValidKind("company", kind)) return BadRequest();
        try
        {
            if (!await saved.SaveAsync(Actor, "company", kind, id, ct, Stamp))
            {
                const string error = "This listing cannot be saved. Check its availability and your company permissions.";
                if (Partial) return StatusCode(409, new { error });
                TempData["CompanySavedError"] = error;
            }
            else
            {
                if (Partial) return Json(new { saved = true });
                TempData["CompanySavedNotice"] = "Added to your saved items.";
            }
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Company shortlist save result could not be confirmed.");
            const string error = "We could not confirm the change. Refresh your saved items before trying again.";
            if (Partial) return StatusCode(503, new { error });
            TempData["CompanySavedError"] = error;
        }
        return RedirectToAction(nameof(Index), new { kind });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-saved"), RequestSizeLimit(4096), RequestFormLimits(ValueCountLimit = 12)]
    public async Task<IActionResult> Remove(string kind, int id, string? q, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || id < 1 || !SavedItemsService.ValidKind("company", kind)) return BadRequest();
        try
        {
            if (!await saved.RemoveAsync(Actor, "company", kind, id, ct, Stamp)) return Forbid();
            TempData["CompanySavedNotice"] = "Removed from saved items.";
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Company shortlist removal result could not be confirmed.");
            TempData["CompanySavedError"] = "We could not confirm the change. Refresh your saved items before trying again.";
        }
        q = (q ?? "").Trim(); if (q.Length > 80) q = q[..80];
        return RedirectToAction(nameof(Index), new { kind, q, page = Math.Max(1, page) });
    }
    private IActionResult Unavailable(Exception ex, bool picker = false)
    {
        logger.LogWarning(ex, "Company shortlist unavailable."); Response.StatusCode = 503;
        var model = new CompanySavedPage { Error = "Saved items are temporarily unavailable. Please try again." };
        return picker && Partial ? PartialView("_Picker", model) : View(picker ? "Browse" : "Index", model);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
