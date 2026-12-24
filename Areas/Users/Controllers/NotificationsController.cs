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
    public async Task<IActionResult> Index(CancellationToken ct, int page = 1)
    {
        var userId = CurrentUserId();
        var preferences = await db.UserPreferences.AsNoTracking().SingleOrDefaultAsync(item => item.UserId == userId, ct);
        var bookingAlerts = preferences?.BookingAlerts ?? true;
        var zone = preferences?.TimeZone ?? "Asia/Amman";
        if (!UpdatePreferencesRequest.TimeZones.ContainsKey(zone)) zone = "Asia/Amman";
        ViewData["TimeZone"] = TimeZoneInfo.FindSystemTimeZoneById(zone);
        ViewData["BookingAlerts"] = bookingAlerts;
        // Load notifications only for the signed-in account.
        var query = db.Notifications.AsNoTracking().Where(item => item.UserId == userId &&
                (bookingAlerts || item.BookingId == null && item.ConsultationId == null));
        const int size = 5;
        var total = await query.CountAsync(ct);
        var pages=Math.Max(1,(int)Math.Ceiling(total/(double)size));
        page=Math.Clamp(page,1,pages);
        ViewData["TotalNotifications"]=total; ViewData["TotalUnread"]=await query.CountAsync(item=>!item.IsRead,ct);
        ViewData["Page"]=page; ViewData["Pages"]=pages;
        var items = await query.OrderByDescending(item => item.CreatedAt).ThenByDescending(item=>item.Id).Skip((page-1)*size).Take(size).ToListAsync(ct);
        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct, int page = 1)
    {
        var item = await db.Notifications.SingleOrDefaultAsync(
            notification => notification.Id == id && notification.UserId == CurrentUserId(), ct);
        if (item is null) return NotFound();
        item.IsRead = true;
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index), new { page = Math.Max(1,page) });
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
