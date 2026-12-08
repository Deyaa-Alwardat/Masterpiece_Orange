using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"), Authorize(Roles = "expert")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SavedController(SavedItemsService saved, IUserProfileService profiles, ILogger<SavedController> logger) : Controller
{
    private const string PortalRole = "expert";

    [HttpGet]
    public async Task<IActionResult> Index(string kind = "spaces", string? q = null, int page = 1, CancellationToken ct = default)
    {
        try
        {
            var model = await saved.LoadAsync(UserId, PortalRole, kind, q, page, ct);
            if (model is null) return Forbid();
            model.Profile = await profiles.GetProfileAsync(UserId, ct);
            return View(model);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Saved items could not be loaded.");
            Response.StatusCode = 503;
            return View(new MemberSavedPage { WithExperts = PortalRole == "user", LoadError = "Saved items are temporarily unavailable. Please try again." });
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-saved"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Save(string kind, int id, CancellationToken ct)
    {
        if (!ModelState.IsValid || id < 1 || !SavedItemsService.ValidKind(PortalRole, kind)) return BadRequest();
        try
        {
            if (!await saved.SaveAsync(UserId, PortalRole, kind, id, ct)) return NotFound();
            TempData["SavedNotice"] = "Added to your saved items.";
        }
        catch (Exception ex) when (DatabaseError(ex)) { ChangeUnavailable(ex); }
        return RedirectToAction(nameof(Index), new { kind });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-saved"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Remove(string kind, int id, string? q, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || id < 1 || !SavedItemsService.ValidKind(PortalRole, kind)) return BadRequest();
        try
        {
            if (!await saved.RemoveAsync(UserId, PortalRole, kind, id, ct)) return NotFound();
            TempData["SavedNotice"] = "Removed from saved items.";
        }
        catch (Exception ex) when (DatabaseError(ex)) { ChangeUnavailable(ex); }
        return RedirectToAction(nameof(Index), new { kind, q = (q ?? "").Length > 80 ? q![..80] : q, page = Math.Clamp(page, 1, 1000) });
    }

    private void ChangeUnavailable(Exception ex)
    {
        logger.LogWarning(ex, "Saved items could not be changed.");
        TempData["SavedNotice"] = "We couldn't confirm the change. Refresh your saved items before trying again.";
    }
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
