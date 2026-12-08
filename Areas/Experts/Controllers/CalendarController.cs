using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"), Authorize(Roles = "expert"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CalendarController(ExpertCalendarService pages, ILogger<CalendarController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet] public Task<IActionResult> Index(DateOnly? date, CancellationToken ct) => ShowAsync(date, null, ct);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("expert-calendar"), RequestSizeLimit(48 * 1024)]
    public async Task<IActionResult> Save([Bind(Prefix = "Edit")] ExpertCalendarEdit form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowAsync(null, form, ct);
        try { await pages.SaveAsync(UserId, Stamp, form, ct); TempData["CalendarMessage"] = "Your weekly availability has been saved. Existing sessions are unchanged."; return RedirectToAction(nameof(Index)); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Your schedule or profile changed. Copy your changes and reload before saving again."); }
        catch (ValidationException ex) { Response.StatusCode = 422; ModelState.AddModelError("", ex.Message); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Expert availability save unavailable."); Response.StatusCode = 503; ModelState.AddModelError("", "We could not confirm the save. Reload your calendar before trying again."); }
        return await ShowAsync(null, form, ct);
    }
    private async Task<IActionResult> ShowAsync(DateOnly? date, ExpertCalendarEdit? draft, CancellationToken ct)
    {
        try { var page = await pages.LoadAsync(UserId, Stamp, date, ct); if(draft is not null) page.Edit = draft; if(!ModelState.IsValid && Response.StatusCode == 200) Response.StatusCode = 422; return View("Index", page); }
        catch(Exception ex) when(DatabaseError(ex)) { logger.LogWarning(ex,"Expert calendar unavailable."); Response.StatusCode = 503; return View("Index",new ExpertCalendarPage { LoadError = "Your calendar is temporarily unavailable. Please try again in a moment." }); }
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
