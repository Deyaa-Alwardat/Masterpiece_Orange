using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApprovalsController(AdminApprovalsService approvals, PrivateApprovalDocuments documents, ILogger<ApprovalsController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(AdminApprovalsQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { return View(await approvals.ListAsync(Actor, Stamp, query, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, bool partial = false, CancellationToken ct = default)
    {
        if (id <= 0) return BadRequest();
        try { var page = await approvals.DetailsAsync(Actor, Stamp, id, ct); return page is null ? NotFound() : partial ? PartialView("_Details", page) : View(page); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpGet]
    public async Task<IActionResult> Document(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        try
        {
            var file = await documents.OpenAsync(Actor, Stamp, id, ct); if (file is null) return NotFound();
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'; frame-ancestors 'none'";
            return File(file.Value.Content, file.Value.MimeType, file.Value.FileName);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Private approval document unavailable."); return StatusCode(503); }
    }
    [HttpGet]
    public async Task<IActionResult> WorkspaceImage(int id, int image, CancellationToken ct)
    {
        if (id <= 0 || image <= 0) return BadRequest();
        try { return PrivateImage(await approvals.WorkspaceImageAsync(Actor, Stamp, id, image, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Approval image unavailable."); return StatusCode(503); }
    }
    [HttpGet]
    public async Task<IActionResult> Avatar(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        try { return PrivateImage(await approvals.AvatarAsync(Actor, Stamp, id, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Approval profile image unavailable."); return StatusCode(503); }
    }
    private IActionResult PrivateImage(byte[]? bytes)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return bytes is null ? NotFound() : File(bytes, "image/jpeg");
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-approvals"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Review(ReviewAdminApproval form, bool partial = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return Failure("Choose a decision and enter a rejection reason of 3–200 characters when declining.", 422, partial);
        try { var page = await approvals.ReviewAsync(Actor, Stamp, form, ct); return partial ? PartialView("_Details", page) : View("Details", page); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This application changed or the review expired. Reopen the latest details.", 409, partial); }
        catch (ValidationException) { return Failure("Check the review note and decision before trying again.", 422, partial); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422, partial); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("admin-approvals"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Confirm(ConfirmAdminOperation form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { await approvals.ConfirmAsync(Actor, Stamp, form.Token, ct); TempData["ApprovalNotice"] = "The application decision was saved and the applicant was notified in the platform."; return RedirectToAction(nameof(Index)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (DbUpdateConcurrencyException) { return Failure("This application changed or the review expired. Reopen the latest details.", 409); }
        catch (AdminOperationException ex) { return Failure(ex.Message, 422); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private IActionResult Failure(string message, int status, bool partial = false)
    { Response.StatusCode = status; var page = new AdminApprovalsPage { Error = message }; return partial ? PartialView("_Details", page) : View("Details", page); }
    private IActionResult Unavailable(Exception ex, bool partial = false)
    { logger.LogWarning(ex, "Approval review unavailable."); return Failure("Approval data is temporarily unavailable. Refresh the latest request before trying again.", 503, partial); }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
