using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ServicesController(DeskServiceRequestService requests, ILogger<ServicesController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        try
        {
            return View(new MemberDeskServicesPage(await requests.MemberChoicesAsync(UserId, ct),
                await requests.CatalogAsync(ct), await requests.GetMineAsync(UserId, ct, true)));
        }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        {
            logger.LogWarning(ex, "Member desk services could not be loaded.");
            Response.StatusCode = 503;
            return View(new MemberDeskServicesPage([], [], [], "Desk services are temporarily unavailable. Please try again."));
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Create(string? reservation, int serviceId, string? note, CancellationToken ct)
    {
        var parts = reservation?.Split(':');
        if (!ModelState.IsValid || parts?.Length != 2 || !int.TryParse(parts[0], out var bookingId) ||
            !int.TryParse(parts[1], out var unitId) || bookingId <= 0 || unitId <= 0 || serviceId <= 0 || note?.Length > 300)
        {
            TempData["ServiceError"] = "Choose a reserved desk, a service, and a note of up to 300 characters.";
            return RedirectToAction(nameof(Index));
        }
        try
        {
            await requests.CreateAsync(UserId, new CreateServiceRequest { BookingId = bookingId, UnitId = unitId, ServiceId = serviceId, Note = note }, ct, true);
            TempData["Message"] = "Request sent to the workspace owner.";
        }
        catch (InvalidOperationException ex) { TempData["ServiceError"] = ex.Message; }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        { logger.LogWarning(ex, "Member service request could not be confirmed."); TempData["ServiceError"] = "We could not confirm the result. Check your request history before trying again."; }
        return RedirectToAction(nameof(Index));
    }
}
