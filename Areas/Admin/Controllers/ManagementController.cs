using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ManagementController(AdminOperationsService operations, ILogger<ManagementController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(AdminManagementQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { return View(await operations.ListAsync(Actor, Stamp, query, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return DatabaseUnavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "accounts", string? intent = null, bool partial = false, CancellationToken ct = default)
    {
        if (id <= 0 || kind is not ("accounts" or "bookings" or "sessions") || intent?.Length > 30) return BadRequest();
        try
        {
            var page = await operations.DetailsAsync(Actor, Stamp, id, kind, intent, ct);
            return page is null ? NotFound() : partial ? PartialView("_Details", page) : View(page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 409, partial); }
        catch (Exception ex) when (DatabaseError(ex)) { return DatabaseUnavailable(ex, partial); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-management"), RequestSizeLimit(8192)]
    public async Task<IActionResult> ReviewAccount(ReviewAdminAccount form, bool partial = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return Failure("Choose a valid role and status, then reopen the account review.", 422, partial);
        try
        {
            var page = await operations.ReviewAccountAsync(Actor, Stamp, form, ct);
            return partial ? PartialView("_Details", page) : View("Details", page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This record changed or the confirmation expired. Reopen it and review the latest details.", 409, partial); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422, partial); }
        catch (Exception ex) when (DatabaseError(ex)) { return DatabaseUnavailable(ex, partial); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-management"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Confirm(ConfirmAdminOperation form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            TempData["AdminManagementNotice"] = await operations.ConfirmAsync(Actor, Stamp, form.Token, ct, form.AttestNoShow);
            return RedirectToAction(nameof(Index));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This record changed or the confirmation expired. Reopen it and review the latest details.", 409); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (BookingRuleException ex) { return Failure(ex.Message, 409); }
        catch (ConsultationRuleException ex) { return Failure(ex.Message, 409); }
        catch (Exception ex) when (DatabaseError(ex)) { return DatabaseUnavailable(ex); }
    }

    private IActionResult Failure(string message, int status, bool partial = false)
    {
        Response.StatusCode = status;
        var page = new AdminManagementPage { Error = message };
        return partial ? PartialView("_Details", page) : View("Details", page);
    }
    private IActionResult DatabaseUnavailable(Exception exception, bool partial = false)
    {
        logger.LogWarning(exception, "Administration management is unavailable.");
        return Failure("The result could not be confirmed. Refresh the latest record before trying again.", 503, partial);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
