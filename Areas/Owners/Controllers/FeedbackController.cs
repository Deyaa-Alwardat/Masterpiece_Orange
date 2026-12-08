using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FeedbackController(OwnerFeedbackService feedback, ILogger<FeedbackController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(int? rating, string? q, string? sort, int page = 1, int? spaceId = null, CancellationToken ct = default)
    {
        try
        {
            var model = await feedback.ListAsync(UserId, rating, q, sort, page, ct, spaceId);
            if (model is null) return spaceId.HasValue ? NotFound() : Forbid();
            return View(model);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, bool partial = false, CancellationToken ct = default)
    {
        try
        {
            var model = await feedback.DetailsAsync(UserId, id, ct);
            if (model is null) return NotFound();
            return partial ? PartialView("_Details", model) : View(model);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }

    private IActionResult Unavailable(Exception ex, bool partial = false)
    {
        logger.LogWarning(ex, "Owner feedback could not be loaded.");
        Response.StatusCode = 503;
        var model = new OwnerFeedbackPage { LoadError = "Reviews are temporarily unavailable. Please try again." };
        return partial ? PartialView("_Details", model) : View("Index", model);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
