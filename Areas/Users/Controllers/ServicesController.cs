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
    public async Task<IActionResult> Create(string? reservation, int serviceId, string? note, CancellationToken ct,
        int? contextBookingId = null, int[]? serviceIds = null)
    {
        var fromBooking = contextBookingId is > 0;
        IActionResult Back() => fromBooking
            ? RedirectToAction("Details", "Bookings", new { area = "Users", id = contextBookingId!.Value, kind = "spaces" }, "booking-assistance")
            : RedirectToAction(nameof(Index));
        string errorKey = fromBooking ? "BookingDeskServiceError" : "ServiceError";
        string messageKey = fromBooking ? "BookingDeskServiceMessage" : "Message";
        var parts = reservation?.Split(':');
        // Existing single-service forms can still submit serviceId.
        int[] selected = serviceIds is { Length: > 0 } ? serviceIds : serviceId == 0 ? [] : [serviceId];
        if (!ModelState.IsValid || parts?.Length != 2 || !int.TryParse(parts[0], out var bookingId) ||
            !int.TryParse(parts[1], out var unitId) || bookingId <= 0 || unitId <= 0 ||
            selected.Length == 0 || selected.Any(id => id <= 0) || note?.Length > 300 || (fromBooking && contextBookingId != bookingId))
        {
            TempData[errorKey] = "Choose a reserved desk and at least one service. Notes can contain up to 300 characters.";
            return Back();
        }
        try
        {
            var created = await requests.CreateBatchAsync(UserId, bookingId, unitId, selected, note, ct, memberActiveOnly: true);
            TempData[messageKey] = created.Count == 1
                ? "Request sent to the workspace owner."
                : "Requests sent to the workspace owner.";
        }
        catch (InvalidOperationException ex) { TempData[errorKey] = ex.Message; }
        catch (Exception ex) when (ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException)
        { logger.LogWarning(ex, "Member service request could not be confirmed."); TempData[errorKey] = "We could not confirm the result. Check your request history before trying again."; }
        return Back();
    }
}
