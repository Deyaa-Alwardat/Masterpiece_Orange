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

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(IUserProfileService profiles, NexusDbContext db, ILogger<ProfileController> logger) : Controller
{
    [HttpGet]
    public Task<IActionResult> Index(CancellationToken ct) => ShowPageAsync(null, ct);

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("owner-profile")]
    [RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> Update([Bind(Prefix = "Edit")] UpdateProfileRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowPageAsync(request, ct);
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            if (!await profiles.UpdateProfileAsync(CurrentUserId(), request, ct, "owner", Stamp)) return NotFound();
            await RefreshCookieAsync(properties, ct);
            TempData["ProfileMessage"] = "Your profile has been saved.";
            return Redirect(Url.Action(nameof(Index)) + "#personal-details");
        }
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
            logger.LogWarning(exception, "Profile save failed for the authenticated owner.");
            ModelState.AddModelError(string.Empty, "Your changes could not be saved. Please try again.");
        }
        return await ShowPageAsync(request, ct);
    }

    [HttpPost, ValidateAntiForgeryToken, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("owner-password")]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowPageAsync(null, ct);
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            var result = await profiles.ChangePasswordAsync(CurrentUserId(), request, ct, "owner", Stamp);
            if (result == PasswordChangeResult.AccountUnavailable) return NotFound();
            if (result == PasswordChangeResult.IncorrectPassword)
                ModelState.AddModelError("Password.CurrentPassword", "Your current password is incorrect.");
            else if (result == PasswordChangeResult.SamePassword)
                ModelState.AddModelError("Password.NewPassword", "Choose a password different from your current password.");
            else
            {
                await RefreshCookieAsync(properties, ct);
                TempData["ProfileMessage"] = "Your password has been changed. Other sessions will be signed out.";
                return Redirect(Url.Action(nameof(Index)) + "#account-security");
            }
        }
        catch (Exception exception) when (exception is SqlException or DbUpdateException)
        {
            Response.StatusCode = 503;
            logger.LogWarning(exception, "Password change failed for the authenticated owner.");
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
        var photo = await profiles.GetAvatarAsync(CurrentUserId(), ct);
        return photo is null ? NotFound() : File(photo, "image/png");
    }

    private async Task<IActionResult> ShowPageAsync(UpdateProfileRequest? draft, CancellationToken ct)
    {
        try
        {
            var profile = await profiles.GetProfileAsync(CurrentUserId(), ct);
            if (profile is null || profile.Role != "owner") return NotFound();
            if (!ModelState.IsValid && Response.StatusCode == 200) Response.StatusCode = 422;
            return View("Index", new ProfilePageViewModel
            {
                PortalRole = "owner", Profile = profile,
                Edit = draft ?? new UpdateProfileRequest
                {
                    Name = profile.Name, Phone = profile.Phone, City = profile.City, Bio = profile.Bio,
                    RowVersion = Convert.ToBase64String(profile.RowVersion)
                }
            });
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, "Owner profile could not be loaded.");
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View("Index", new ProfilePageViewModel { PortalRole = "owner", LoadError = "We can't load your profile right now. Please try again in a moment." });
        }
    }

    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private async Task RefreshCookieAsync(AuthenticationProperties? properties, CancellationToken ct)
    {
        var current = await db.Users.AsNoTracking().Where(user => user.Id == CurrentUserId() && user.Status == "active" && user.Role == "owner")
            .Select(user => new { user.Name, user.SecurityStamp }).SingleAsync(ct);
        var claims = User.Claims.Where(claim => claim.Type != ClaimTypes.Name && claim.Type != "nexus_security_stamp").ToList();
        claims.Add(new Claim(ClaimTypes.Name, current.Name));
        claims.Add(new Claim("nexus_security_stamp", current.SecurityStamp));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), properties);
    }
}
