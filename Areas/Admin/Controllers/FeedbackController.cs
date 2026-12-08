using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FeedbackController(AdminReviewsService reviews, ILogger<FeedbackController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet]
    public async Task<IActionResult> Index(AdminReviewsQuery query, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try { return View(await reviews.ListAsync(Actor, Stamp, query, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, bool partial = false, CancellationToken ct = default)
    {
        if (id <= 0) return BadRequest();
        try { var page = await reviews.DetailsAsync(Actor, Stamp, id, ct); return page is null ? NotFound() : partial ? PartialView("_Details", page) : View(page); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    private IActionResult Unavailable(Exception exception, bool partial = false)
    {
        logger.LogWarning(exception, "Administration reviews unavailable."); Response.StatusCode = 503;
        var page = new AdminReviewsPage { Error = "Review data is temporarily unavailable. Refresh the page and try again." };
        return partial ? PartialView("_Details", page) : View("Index", page);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
