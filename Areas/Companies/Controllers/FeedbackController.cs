using System.ComponentModel.DataAnnotations;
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
public sealed class FeedbackController(CompanyFeedbackService pages, ILogger<FeedbackController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private bool Partial => Request.Headers["X-Nexus-Partial"] == "company-feedback";

    [HttpGet]
    public async Task<IActionResult> Index(CompanyFeedbackQuery filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { var page = await pages.ListAsync(Actor, Stamp, filter, ct); return page is null ? Forbid() : View(page); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Write(int id, string kind = "spaces", CancellationToken ct = default)
    {
        try { var page = await pages.FormAsync(Actor, Stamp, id, kind, ct); if (page is null) return NotFound(); return Partial ? PartialView("_Form", page) : View(page); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-feedback"), RequestSizeLimit(16384), RequestFormLimits(ValueCountLimit = 32)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] CompanyReviewDraft form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) return await FormError(form, "Choose a rating from 1 to 5, up to 3 highlights and a comment of up to 1,000 characters.", 422, ct);
            if (!await pages.PublishAsync(Actor, Stamp, form, ct)) return NotFound();
            TempData["CompanyReviewNotice"] = "Your review has been published. Thank you for sharing your experience.";
            return Partial ? Json(new { redirect = Url.Action(nameof(Index), new { tab = "given" }) }) : RedirectToAction(nameof(Index), new { tab = "given" });
        }
        catch (ValidationException) { return await FormError(form, "Choose a rating from 1 to 5, up to 3 highlights and a comment of up to 1,000 characters.", 422, ct); }
        catch (ReviewRuleException ex) { return await FormError(form, ex.Message, 422, ct); }
        catch (DbUpdateConcurrencyException) { return await FormError(form, "The reservation changed or your review form expired. Open it again.", 409, ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { return await FormError(form, "This reservation has already been reviewed. Check your submitted reviews.", 409, ct); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company review result could not be confirmed."); return await FormError(form, "We could not confirm the result. Check your submitted reviews before trying again.", 503, ct); }
    }

    private async Task<IActionResult> FormError(CompanyReviewDraft form, string error, int status, CancellationToken ct)
    {
        CompanyFeedbackPage? page;
        try { page = await pages.FormAsync(Actor, Stamp, form.Id, form.Kind, ct, recover: true); if (page is null) return NotFound(); }
        catch (Exception ex) when (DatabaseError(ex)) { page = new(); }
        page.Form = form; page.Error = error; page.CanSubmit = page.CanSubmit && status == 422;
        Response.StatusCode = status; return Partial ? PartialView("_Form", page) : View("Write", page);
    }
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company reviews unavailable."); Response.StatusCode = 503;
        var page = new CompanyFeedbackPage { Error = "Company reviews are temporarily unavailable. Please try again.", CanSubmit = false };
        return Partial ? PartialView("_Form", page) : View("Index", page);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
