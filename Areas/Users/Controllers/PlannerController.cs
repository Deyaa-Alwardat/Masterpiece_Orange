using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlannerController(DayPlanService planner, AssistantHandoff handoffs, ILogger<PlannerController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet, ActionName("Find")]
    public IActionResult FindPage() => RedirectToAction(nameof(Index));

    [HttpGet, ActionName("Understand")]
    public IActionResult UnderstandPage() => RedirectToAction(nameof(Index));
    [HttpGet]
    public async Task<IActionResult> Index(int? id, string? handoff, CancellationToken ct)
    {
        try
        {
            var page = await planner.LoadAsync(UserId, Stamp, ct);
            if(!id.HasValue)page.Form.Prompt=handoffs.Read(UserId,Stamp,"plan",handoff)??page.Form.Prompt;
            if (id.HasValue)
            {
                var criteria = await planner.ReadAsync(UserId, Stamp, id.Value, ct);
                if (criteria is null) return NotFound();
                page.Form = criteria;
                page.PlanId = id;
                page.BookedDetails=await planner.ReadBookedAsync(UserId,Stamp,id.Value,ct);
                if(page.BookedDetails is not null){page.SelectedSpaceId=page.BookedDetails.SpaceId;return View("Details",page);}
                try { await planner.FindAsync(page, UserId, Stamp, false, ct); }
                catch (ValidationException e) { page.Error = e.Message; }
            }
            return View(page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (DatabaseError(e)) { return Unavailable(e); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, int spaceId, CancellationToken ct)
    {
        try
        {
            // Only the member who created this plan can read its criteria.
            var criteria = await planner.ReadAsync(UserId, Stamp, id, ct);
            if (criteria is null) return NotFound();
            var page = await planner.LoadAsync(UserId, Stamp, ct);
            page.Form = criteria;
            page.PlanId = id;
            page.SelectedSpaceId = spaceId;
            page.BookedDetails=await planner.ReadBookedAsync(UserId,Stamp,id,ct);
            if(page.BookedDetails is not null){page.SelectedSpaceId=page.BookedDetails.SpaceId;return Request.Headers["X-Requested-With"]=="XMLHttpRequest"?PartialView("_PlanDetails",page):View(page);}
            // Recheck current prices and availability; a saved suggestion is not a hold.
            try { await planner.FindAsync(page, UserId, Stamp, false, ct); }
            catch (ValidationException e) { page.Error = e.Message; }
            return Request.Headers["X-Requested-With"] == "XMLHttpRequest"
                ? PartialView("_PlanDetails", page) : View(page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (DatabaseError(e)) { return Unavailable(e); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("day-planner-ai"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Understand(PlannerPrompt request, CancellationToken ct)
    {
        try
        {
            var page = await planner.LoadAsync(UserId, Stamp, ct);
            page.Form.Prompt = request.Prompt ?? "";
            if (!ModelState.IsValid) { page.Error = "Describe your day using 5–1,200 characters."; Response.StatusCode = 422; return View("Index", page); }
            try
            {
                page.Form = await planner.UnderstandAsync(UserId, Stamp, request.Prompt!, ct);
                page.Understood = true;
                await planner.FindAsync(page, UserId, Stamp, true, ct);
                ModelState.Clear();
                if (page.PlanId.HasValue) return RedirectToAction(nameof(Index), new { id = page.PlanId });
            }
            catch (PlannerAiException e) { page.Error = e.Message; Response.StatusCode = 422; }
            catch (ValidationException) { page.Error = "Some interpreted details need clarification. Rephrase your request or use the fields below."; Response.StatusCode = 422; }
            return View("Index", page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (DatabaseError(e)) { return Unavailable(e); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-match"), RequestSizeLimit(12288)]
    public async Task<IActionResult> Find([Bind(Prefix = "Form")] DayPlanCriteria form, CancellationToken ct)
    {
        try
        {
            var page = await planner.LoadAsync(UserId, Stamp, ct); page.Form = form;
            if (!ModelState.IsValid) { ViewData["EditRequirements"] = true; page.Error = "Check the planning fields before finding options."; Response.StatusCode = 422; return View("Index", page); }
            try
            {
                await planner.FindAsync(page, UserId, Stamp, true, ct);
                if (page.PlanId.HasValue) return RedirectToAction(nameof(Index), new { id = page.PlanId });
            }
            catch (ValidationException e) { ViewData["EditRequirements"] = true; page.Error = e.Message; Response.StatusCode = 422; }
            return View("Index", page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception e) when (DatabaseError(e)) { return Unavailable(e); }
    }
    private IActionResult Unavailable(Exception e)
    {
        logger.LogWarning(e, "Day planner data is unavailable."); Response.StatusCode = 503;
        return View("Index", new DayPlannerPage { LoadError = "Planning data is temporarily unavailable. Please try again." });
    }
    private static bool DatabaseError(Exception e) => e is SqlException or DbUpdateException || e.GetBaseException() is SqlException;
}
public sealed class PlannerPrompt
{
    [Required, StringLength(1200, MinimumLength = 5)] public string? Prompt { get; set; }
}
