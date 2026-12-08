using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController(CompanyDashboardService dashboard, ILogger<DashboardController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try { var page = await dashboard.LoadAsync(UserId, ct); return page is null ? Forbid() : View(page); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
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
