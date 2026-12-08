using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

[Authorize, Route("Common/Notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(NexusDbContext db, IAntiforgery antiforgery,
    ILogger<NotificationsController> logger) : Controller
{
    // The cookie identifies the account. Posted ids never choose a recipient.
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    private Task<bool> ActiveAsync(CancellationToken ct) => db.Users.AnyAsync(u =>
        u.Id == UserId && u.SecurityStamp == Stamp && u.Role == Role && u.Status == "active", ct);

    private IQueryable<Notification> Visible() => db.Notifications.Where(n => n.UserId == UserId &&
        (n.BookingId == null && n.ConsultationId == null ||
         !db.UserPreferences.Any(p => p.UserId == UserId && !p.BookingAlerts)));

    [HttpGet("Feed"), EnableRateLimiting("notification-feed")]
    public async Task<IActionResult> Feed(bool unreadOnly = false, CancellationToken ct = default)
    {
        try
        {
            if (!await ActiveAsync(ct)) return Unauthorized();
            var query = Visible().AsNoTracking();
            var unread = await query.CountAsync(n => !n.IsRead, ct);
            if (unreadOnly) query = query.Where(n => !n.IsRead);
            var rows = await query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(40).ToListAsync(ct);
            var token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken;
            return Json(new
            {
                unread,
                token,
                items = rows.Select(n => new
                {
                    n.Id, n.Title, n.Body, n.Type, read = n.IsRead,
                    at = new DateTimeOffset(DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc)).ToUnixTimeMilliseconds(),
                    href = Destination(n)
                })
            });
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost("Read"), ValidateAntiForgeryToken, RequestSizeLimit(2048), EnableRateLimiting("notification-read")]
    public async Task<IActionResult> Read(int? id, bool all = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || (all && id.HasValue) || (!all && (!id.HasValue || id <= 0))) return BadRequest();
        try
        {
            if (!await ActiveAsync(ct)) return Unauthorized();
            var query = Visible();
            if (id.HasValue)
            {
                query = query.Where(n => n.Id == id.Value);
                if (!await query.AnyAsync(ct)) return NotFound();
            }
            await query.Where(n => !n.IsRead).ExecuteUpdateAsync(update => update.SetProperty(n => n.IsRead, true), ct);
            return NoContent();
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    private string Destination(Notification n)
    {
        // Existing notification links may never point outside this application.
        if (!string.IsNullOrWhiteSpace(n.Href) && Url.IsLocalUrl(n.Href) &&
            n.Href.StartsWith('/') && !n.Href.Contains('\\') && !n.Href.Any(char.IsControl)) return n.Href;
        if (Role == "user" && (n.BookingId.HasValue || n.ConsultationId.HasValue))
            return $"/Users/Bookings/Details?id={n.BookingId ?? n.ConsultationId}&kind={(n.BookingId.HasValue ? "spaces" : "sessions")}";
        if (Role == "expert" && n.ConsultationId.HasValue) return $"/Experts/Meetings/Details/{n.ConsultationId}";
        if (Role == "owner" && n.BookingId.HasValue) return $"/Owners/Bookings/Details/{n.BookingId}?kind=booking";
        if (Role == "company" && (n.BookingId.HasValue || n.ConsultationId.HasValue))
            return $"/Companies/Bookings/Details?id={n.BookingId ?? n.ConsultationId}&kind={(n.BookingId.HasValue ? "spaces" : "sessions")}";
        return "";
    }

    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Account notifications are temporarily unavailable.");
        return StatusCode(503, new { message = "Notifications are temporarily unavailable. Please try again." });
    }
    private static bool DatabaseError(Exception ex) => ex is Microsoft.Data.SqlClient.SqlException or DbUpdateException;
}
