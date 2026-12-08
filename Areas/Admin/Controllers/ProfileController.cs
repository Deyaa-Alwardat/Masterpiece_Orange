using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Roles = "admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(NEXUS_Masterpiece_Orange.Areas.Admin.Services.AdminProfileService profiles, ILogger<ProfileController> logger) : Controller
{
    [HttpGet]
    public Task<IActionResult> Index(CancellationToken ct) => ShowPageAsync(null, ct);

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("admin-profile")]
    [RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> Update([Bind(Prefix = "Edit")] UpdateProfileRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowPageAsync(request, ct);
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            var session = await profiles.UpdateAsync(CurrentUserId(), Stamp, request, ct);
            await RefreshCookieAsync(properties, session);
            TempData["ProfileMessage"] = "Your profile has been saved.";
            return Redirect(Url.Action(nameof(Index)) + "#personal-details");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ValidationException exception)
        {
            Response.StatusCode = 422;
            ModelState.AddModelError("Edit.AvatarUpload", exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            Response.StatusCode = 409;
            ModelState.AddModelError(string.Empty, "Your profile changed in another tab. Reload this page before saving again.");
            ViewData["ProfileConflict"] = true;
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException or IOException)
        {
            Response.StatusCode = 503;
            logger.LogWarning(exception, "Profile save failed for the authenticated administrator.");
            ModelState.AddModelError(string.Empty, "Your changes could not be saved. Please try again.");
        }
        return await ShowPageAsync(request, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("admin-password")]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowPageAsync(null, ct);
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            var changed = await profiles.ChangePasswordAsync(CurrentUserId(), Stamp, request, ct);
            var result = changed.Result;
            if (result == PasswordChangeResult.AccountUnavailable) return NotFound();
            if (result == PasswordChangeResult.IncorrectPassword)
                ModelState.AddModelError("Password.CurrentPassword", "Your current password is incorrect.");
            else if (result == PasswordChangeResult.SamePassword)
                ModelState.AddModelError("Password.NewPassword", "Choose a password different from your current password.");
            else
            {
                await RefreshCookieAsync(properties, changed.CurrentSession!);
                TempData["ProfileMessage"] = "Your password has been changed. Other sessions will be signed out.";
                return Redirect(Url.Action(nameof(Index)) + "#account-security");
            }
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ModelState.AddModelError("", "Your profile changed in another tab. Reload this page before saving again."); }
        catch (Exception exception) when (DatabaseError(exception))
        {
            Response.StatusCode = 503;
            logger.LogWarning(exception, "Password change failed for the authenticated administrator.");
            ModelState.AddModelError(string.Empty, "Your password could not be changed. Please try again.");
        }
        // Password values are never put back into HTML or TempData.
        return await ShowPageAsync(null, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Avatar(CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        try { var photo = await profiles.AvatarAsync(CurrentUserId(), Stamp, ct); return photo is null ? NotFound() : File(photo, "image/png"); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Administrator avatar unavailable."); return StatusCode(503); }
    }

    private async Task<IActionResult> ShowPageAsync(UpdateProfileRequest? draft, CancellationToken ct)
    {
        try
        {
            var page = await profiles.LoadAsync(CurrentUserId(), Stamp, ct);
            if (draft is not null) page.Edit = draft;
            if (!ModelState.IsValid && Response.StatusCode == 200) Response.StatusCode = 422;
            return View("Index", page);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (Exception exception) when (DatabaseError(exception))
        {
            logger.LogWarning(exception, "Administrator profile unavailable.");
            Response.StatusCode = 503;
            return View("Index", new ProfilePageViewModel { PortalRole = "admin", LoadError = "We can't load your profile right now. Please try again in a moment." });
        }
    }

    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private Task RefreshCookieAsync(AuthenticationProperties? properties, NEXUS_Masterpiece_Orange.Areas.Admin.Services.AdminProfileService.Session current)
    {
        var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name && c.Type != "nexus_security_stamp").ToList();
        claims.Add(new Claim(ClaimTypes.Name, current.Name));
        claims.Add(new Claim("nexus_security_stamp", current.Stamp));
        return HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
    }

    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
