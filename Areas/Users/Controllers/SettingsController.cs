using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(UserSettingsService settings, IUserProfileService profiles, BrowserPushService push, NexusDbContext db, ILogger<SettingsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? notice, string? section, string? status, int page, int? request, CancellationToken ct)
    {
        if (notice.HasValue)
        {
            // A push link never exposes another member's notification, even after switching accounts.
            ViewData["MemberNotice"] = await db.Notifications.AsNoTracking().Where(x => x.Id == notice && x.UserId == CurrentUserId())
                .Select(x => new MemberNotice(x.Id, x.Title, x.Body)).SingleOrDefaultAsync(ct);
        }
        return await ShowPageAsync(null, null, ct, section == "support", status, page, request);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("settings")]
    public async Task<IActionResult> DismissNotice(int id, CancellationToken ct)
    {
        await db.Notifications.Where(x => x.Id == id && x.UserId == CurrentUserId())
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true), ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("settings"), RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Save([Bind(Prefix = "Edit")] UpdatePreferencesRequest request, CancellationToken ct)
    {
        ViewData["SettingsSaveFailed"] = true;
        if (!ModelState.IsValid)
        {
            if (ModelState.TryGetValue("Edit.Version", out var version) && version.Errors.Count > 0)
                ViewData["SettingsConflict"] = true;
            return await ShowPageAsync(request, null, ct);
        }
        try
        {
            if (!await settings.SavePreferencesAsync(CurrentUserId(), request, ct)) return NotFound();
            TempData["SettingsMessage"] = "Your settings have been saved.";
            return Redirect(Url.Action(nameof(Index)) + "#preferences");
        }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError(string.Empty, "Your settings changed in another tab. Reload the latest settings before saving again.");
            ViewData["SettingsConflict"] = true;
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            logger.LogError(exception, "Member settings could not be saved.");
            ModelState.AddModelError(string.Empty, "Your settings could not be saved. Please try again.");
        }
        return await ShowPageAsync(request, null, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-support"), RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> SendSupport([Bind(Prefix = "Support")] CreateMemberSupportRequest request, bool focused, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowPageAsync(null, request, ct, focused);
        try
        {
            var id = await settings.CreateSupportAsync(CurrentUserId(), request, ct);
            if (id is null) return NotFound();
            TempData["SettingsMessage"] = "Your support request has been received. You can follow it below.";
            return Redirect(Url.Action(nameof(Index), new { section = focused ? "support" : null, request = focused ? id : null }) + "#request-" + id.Value);
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            logger.LogError(exception, "Member support request could not be saved.");
            ModelState.AddModelError(string.Empty, "Your request could not be sent. Your message is still here; please try again.");
            return await ShowPageAsync(null, request, ct, focused);
        }
    }

    private async Task<IActionResult> ShowPageAsync(UpdatePreferencesRequest? edit, CreateMemberSupportRequest? support, CancellationToken ct, bool focused = false, string? status = null, int page = 1, int? selectedId = null)
    {
        ViewData["SupportOnly"] = focused;
        try
        {
            var profile = await profiles.GetProfileAsync(CurrentUserId(), ct);
            if (profile is null) return NotFound();
            var saved = await settings.GetPreferencesAsync(CurrentUserId(), ct);
            return View("Index", new SettingsPageViewModel
            {
                Profile = profile, SavedTimeZone = saved.TimeZone,
                BrowserPush = await push.StateAsync(HttpContext, CurrentUserId(), ct), Notice = ViewData["MemberNotice"] as MemberNotice,
                Edit = edit ?? new UpdatePreferencesRequest { EmailNotifications = saved.EmailNotifications, BookingAlerts = saved.BookingAlerts, MarketingEmails = saved.MarketingEmails, TimeZone = saved.TimeZone, Version = saved.Version },
                Support = support ?? new(),
                SupportHistory = focused ? await settings.GetSupportHistoryAsync(CurrentUserId(), status, page, selectedId, ct) : null,
                Tickets = focused ? [] : await settings.GetTicketsAsync(CurrentUserId(), ct)
            });
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Member settings could not be loaded.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("Index", new SettingsPageViewModel { LoadError = "We can't load your settings right now. Please try again in a moment." });
        }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
