using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(AdminSettingsService settings, ILogger<SettingsController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(string group = "fees", CancellationToken ct = default)
    {
        if (PlatformSettingCatalog.Group(group).Length == 0) return BadRequest();
        try { return View(await settings.LoadAsync(Actor, Stamp, group, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-settings"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Review(PlatformSettingsEdit form, bool partial = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return Failure("Check the displayed settings and try again.", 422, partial);
        try { var page = await settings.ReviewAsync(Actor, Stamp, form, ct); return partial ? PartialView("_Review", page) : View("Review", page); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ValidationException ex) { return Failure(ex.Message, 422, partial); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422, partial); }
        catch (DbUpdateConcurrencyException) { return Failure("Settings changed or the review expired. Reload and review the latest values.", 409, partial); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-settings"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Confirm(ConfirmAdminOperation form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { var group = await settings.ConfirmAsync(Actor, Stamp, form.Token, ct); TempData["PlatformSettingsMessage"] = "Your reviewed platform settings have been saved."; return RedirectToAction(nameof(Index), new { group }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (DbUpdateConcurrencyException) { return Failure("Settings changed or the review expired. Reload and review the latest values.", 409); }
        catch (ValidationException) { return Failure("Check the displayed settings and try again.", 422); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private IActionResult Failure(string message, int status, bool partial = false) { Response.StatusCode = status; var page = new PlatformSettingsPage { Error = message }; return partial ? PartialView("_Review", page) : View("Review", page); }
    private IActionResult Unavailable(Exception ex, bool partial = false) { logger.LogWarning(ex, "Platform settings unavailable."); return Failure("Platform settings are temporarily unavailable. Reload before trying again.", 503, partial); }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
