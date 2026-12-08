using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SettingsController(UserSettingsService settings, IUserProfileService profiles, BrowserPushService push, NexusDbContext db, ILogger<SettingsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? notice, CancellationToken ct)
    {
        try
        {
            if (notice.HasValue)
                ViewData["MemberNotice"] = await db.Notifications.AsNoTracking().Where(x => x.Id == notice && x.UserId == CurrentUserId())
                    .Select(x => new MemberNotice(x.Id, x.Title, x.Body)).SingleOrDefaultAsync(ct);
            return await ShowPageAsync(null, null, ct);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("settings"), RequestSizeLimit(4096)]
    public async Task<IActionResult> DismissNotice(int id, CancellationToken ct)
    {
        try
        {
            await db.Notifications.Where(x => x.Id == id && x.UserId == CurrentUserId() && db.Users.Any(u => u.Id == x.UserId && u.Role == "company" && u.Status == "active" && u.SecurityStamp == Stamp)).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true), ct);
            return Redirect(Url.Action(nameof(Index)) + "#account-updates");
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("settings"), RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Save([Bind(Prefix = "Edit")] UpdatePreferencesRequest request, CancellationToken ct)
    {
        ViewData["SettingsSaveFailed"] = true;
        if (!ModelState.IsValid)
        {
            if (ModelState.TryGetValue("Edit.Version", out var version) && version.Errors.Count > 0)
                ViewData["SettingsConflict"] = true;
            Response.StatusCode = 422;
            return await ShowPageAsync(request, null, ct);
        }
        try
        {
            if (!await settings.SavePreferencesAsync(CurrentUserId(), request, ct, "company", Stamp)) return NotFound();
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
            logger.LogError(exception, "Company settings could not be saved.");
            ModelState.AddModelError(string.Empty, "Your settings could not be saved. Please try again.");
        }
        Response.StatusCode = ViewData["SettingsConflict"] is true ? 409 : 422;
        return await ShowPageAsync(request, null, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-support"), RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> SendSupport([Bind(Prefix = "Support")] CreateMemberSupportRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) { Response.StatusCode = 422; return await ShowPageAsync(null, request, ct); }
        try
        {
            var id = await settings.CreateSupportAsync(CurrentUserId(), request, ct, "company", Stamp);
            if (id is null) return NotFound();
            TempData["SettingsMessage"] = "Your support request has been received. You can follow it below.";
            return Redirect(Url.Action(nameof(Index)) + "#request-" + id.Value);
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            logger.LogError(exception, "Company support request could not be saved.");
            ModelState.AddModelError(string.Empty, "Your request could not be sent. Your message is still here; please try again.");
            Response.StatusCode = 422;
            return await ShowPageAsync(null, request, ct);
        }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("expert-password"), RequestSizeLimit(8192)]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordRequest request, CancellationToken ct)
    {
        ViewData["PasswordOpen"] = true;
        try
        {
            if (ModelState.IsValid)
            {
                var properties = (await HttpContext.AuthenticateAsync()).Properties;
                var result = await profiles.ChangePasswordAsync(CurrentUserId(), request, ct, "company", Stamp);
                if (result == PasswordChangeResult.AccountUnavailable) return NotFound();
                if (result == PasswordChangeResult.IncorrectPassword) ModelState.AddModelError("Password.CurrentPassword", "Your current password is incorrect.");
                else if (result == PasswordChangeResult.SamePassword) ModelState.AddModelError("Password.NewPassword", "Choose a password different from your current password.");
                else
                {
                    var current = await db.Users.AsNoTracking().Where(u => u.Id == CurrentUserId()).Select(u => new { u.Name, u.SecurityStamp }).SingleAsync(ct);
                    var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name && c.Type != "nexus_security_stamp").ToList();
                    claims.Add(new Claim(ClaimTypes.Name, current.Name)); claims.Add(new Claim("nexus_security_stamp", current.SecurityStamp));
                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
                    TempData["SettingsMessage"] = "Your password has been changed. Other sessions will be signed out.";
                    return Redirect(Url.Action(nameof(Index)) + "#account-security");
                }
            }
        }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company password change unavailable."); ModelState.AddModelError(string.Empty, "Your password could not be changed. Please try again."); }
        // Password inputs have no value attributes and are never copied into a draft or TempData.
        Response.StatusCode = 422;
        return await ShowPageAsync(null, null, ct);
    }

    private async Task<IActionResult> ShowPageAsync(UpdatePreferencesRequest? edit, CreateMemberSupportRequest? support, CancellationToken ct)
    {
        try
        {
            var profile = await profiles.GetProfileAsync(CurrentUserId(), ct);
            if (profile is null || profile.Role != "company") return NotFound();
            var saved = await settings.GetPreferencesAsync(CurrentUserId(), ct);
            return View("Index", new SettingsPageViewModel
            {
                PortalRole = "company",
                Profile = profile, SavedTimeZone = saved.TimeZone,
                BrowserPush = await push.StateAsync(HttpContext, CurrentUserId(), ct), Notice = ViewData["MemberNotice"] as MemberNotice,
                Edit = edit ?? new UpdatePreferencesRequest { EmailNotifications = saved.EmailNotifications, BookingAlerts = saved.BookingAlerts, MarketingEmails = saved.MarketingEmails, TimeZone = saved.TimeZone, Version = saved.Version },
                Support = support ?? new(), Tickets = await settings.GetTicketsAsync(CurrentUserId(), ct),
                Notices = await db.Notifications.AsNoTracking().Where(n => n.UserId == CurrentUserId() && (saved.BookingAlerts || n.BookingId == null && n.ConsultationId == null))
                    .OrderByDescending(n => n.Id).Take(10).Select(n => new SettingsNotice(n.Id, n.Title, n.Body, n.CreatedAt, n.IsRead)).ToListAsync(ct)
            });
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Company settings could not be loaded.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("Index", new SettingsPageViewModel { PortalRole = "company", LoadError = "We can't load your settings right now. Please try again in a moment." });
        }
    }

    private IActionResult Unavailable(Exception ex)
    {
        logger.LogWarning(ex, "Company settings unavailable."); Response.StatusCode = 503;
        return View("Index", new SettingsPageViewModel { PortalRole = "company", LoadError = "We can't load your settings right now. Please try again in a moment." });
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;

    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
