using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Experts.Services;
using NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.Controllers;

[Area("Experts"), Authorize(Roles = "expert"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(ExpertProfileService pages, IUserProfileService profiles, ILogger<ProfileController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet] public Task<IActionResult> Index(CancellationToken ct) => ShowAsync(null, ct);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("expert-profile")]
    [RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> Update([Bind(Prefix = "Edit")] ExpertProfileEdit form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return await ShowAsync(form, ct);
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            await pages.SaveAsync(UserId, Stamp, form, ct);
            var current = await profiles.GetProfileAsync(UserId, ct);
            var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name).ToList();
            claims.Add(new(ClaimTypes.Name, current!.Name));
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
            TempData["ExpertProfileMessage"] = "Your expert profile has been saved.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateConcurrencyException)
        {
            // Keep the draft but do not silently attach a fresh confirmation to stale data.
            Response.StatusCode = 409;
            ModelState.AddModelError("", "This profile changed or the edit expired. Copy your changes, reload the profile, and review the latest data before saving.");
        }
        catch (ValidationException ex) { Response.StatusCode = 422; ModelState.AddModelError("", ex.Message); }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Expert profile update unavailable.");
            Response.StatusCode = 503;
            ModelState.AddModelError("", "We could not confirm the save. Reload your profile before trying again.");
        }
        return await ShowAsync(form, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Avatar(CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        var bytes = await profiles.GetAvatarAsync(UserId, ct);
        return bytes is null ? NotFound() : File(bytes, "image/png");
    }

    private async Task<IActionResult> ShowAsync(ExpertProfileEdit? draft, CancellationToken ct)
    {
        try
        {
            var page = await pages.LoadAsync(UserId, Stamp, ct);
            if (draft is not null) page.Edit = draft;
            if (!ModelState.IsValid && Response.StatusCode == 200) Response.StatusCode = 422;
            return View("Index", page);
        }
        catch (Exception ex) when (DatabaseError(ex))
        {
            logger.LogWarning(ex, "Expert profile unavailable.");
            Response.StatusCode = 503;
            return View("Index", new ExpertProfilePage { LoadError = "Your profile is temporarily unavailable. Please try again in a moment." });
        }
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
