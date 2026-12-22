using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(CompanyDashboardService dashboard, VerificationDocumentService verification, ILogger<DashboardController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            var page = await dashboard.LoadAsync(UserId, ct);
            if (page is null) return Forbid();
            if (page.Status == "pending")
                ViewData["VerificationSubmitted"] = (await verification.GetMineAsync(UserId, ct))?.Status is "pending" or "approved";
            return View(page);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> UploadVerification(IFormFile? file, string? documentType, CancellationToken ct)
    {
        try
        {
            if ((await dashboard.LoadAsync(UserId, ct))?.Status != "pending") return Forbid();
            if (file is null) throw new InvalidOperationException("Attach a company document first.");
            await verification.SubmitAsync(UserId, new SubmitVerificationRequest { DocumentType = documentType, Files = [file] }, ct);
        }
        catch (InvalidOperationException ex) { TempData["CompanyVerificationError"] = ex.Message; }
        catch (Exception ex) when (DatabaseError(ex) || ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Company verification upload failed.");
            TempData["CompanyVerificationError"] = "Your document could not be submitted. Refresh and try again.";
        }
        return RedirectToAction(nameof(Index));
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, string kind = "booking", bool partial = false, CancellationToken ct = default)
    {
        try { var detail = await dashboard.DetailsAsync(UserId, id, kind, ct); if (detail is null) return NotFound(); return partial ? PartialView("_Details", detail) : View(detail); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    private IActionResult Unavailable(Exception ex, bool partial = false)
    {
        logger.LogWarning(ex, "Company dashboard unavailable."); Response.StatusCode = 503;
        var page = new CompanyDashboardPage { LoadError = "Your company dashboard is temporarily unavailable. Please try again." };
        return partial ? PartialView("_Details", new CompanyDashboardDetails { Page = page }) : View("Index", page);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
