using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class NotificationsController(NexusDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var userId = CurrentUserId();
        var preferences = await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(item => item.UserId == userId, ct);
        var bookingAlerts = preferences?.BookingAlerts ?? true;
        var zone = preferences?.TimeZone ?? "Asia/Amman";
        if (!UpdatePreferencesRequest.TimeZones.ContainsKey(zone)) zone = "Asia/Amman";
        ViewData["TimeZone"] = TimeZoneInfo.FindSystemTimeZoneById(zone);
        ViewData["BookingAlerts"] = bookingAlerts;
        // Load notifications only for the signed-in account.
        var items = await db.Notifications.AsNoTracking().Where(item => item.UserId == userId &&
                (bookingAlerts || item.BookingId == null && item.ConsultationId == null))
            .OrderByDescending(item => item.CreatedAt).Take(100).ToListAsync(ct);
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        var item = await db.Notifications.SingleOrDefaultAsync(
            notification => notification.Id == id && notification.UserId == CurrentUserId(), ct);
        if (item is null) return NotFound();
        item.IsRead = true;
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
