using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(CompanyProfileService pages, IUserProfileService profiles, NexusDbContext accounts, ILogger<ProfileController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    [HttpGet] public Task<IActionResult> Index(CancellationToken ct) => ShowAsync(null, null, ct);

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-profile"), RequestSizeLimit(4 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 4 * 1024 * 1024)]
    public async Task<IActionResult> UpdatePersonal([Bind(Prefix = "Personal")] UpdateProfileRequest form, CancellationToken ct)
    {
        if (!ModelState.IsValid) { Response.StatusCode = 422; return await ShowAsync(form, null, ct); }
        try
        {
            var properties = (await HttpContext.AuthenticateAsync()).Properties;
            if (!await pages.UpdatePersonalAsync(UserId, Stamp, form, ct)) return NotFound();
            var current = await profiles.GetProfileAsync(UserId, ct);
            if (current is null) return NotFound();
            var claims = User.Claims.Where(c => c.Type != ClaimTypes.Name).ToList(); claims.Add(new Claim(ClaimTypes.Name, current.Name));
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
            TempData["CompanyProfileMessage"] = "Your personal details have been saved.";
            return Redirect(Url.Action(nameof(Index)) + "#personal-details");
        }
        catch (ValidationException ex) { Response.StatusCode = 422; ModelState.AddModelError("Personal.AvatarUpload", ex.Message); }
        catch (DbUpdateConcurrencyException) { Response.StatusCode = 409; ViewData["PersonalConflict"] = true; ModelState.AddModelError("Personal.RowVersion", "Your personal profile changed in another tab. Reload the latest profile before saving."); }
        catch (Exception ex) when (DatabaseError(ex) || ex is IOException) { logger.LogWarning(ex, "Company representative profile save failed."); Response.StatusCode = 503; ModelState.AddModelError("Personal.Name", "Your changes could not be saved. Please try again."); }
        return await ShowAsync(form, null, ct);
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-profile"), RequestSizeLimit(16384)]
    public async Task<IActionResult> UpdateCompany([Bind(Prefix = "CompanyEdit")] CompanyProfileEdit form, CancellationToken ct)
    {
        if (!ModelState.IsValid) { Response.StatusCode = 422; return await ShowAsync(null, form, ct); }
        try
        {
            var result = await pages.UpdateCompanyAsync(UserId, Stamp, form, ct);
            if (!result.HasValue) return NotFound();
            TempData["CompanyProfileMessage"] = result.Value ? "Your company identity changes were saved and submitted for review." : "Your company details have been saved.";
            return Redirect(Url.Action(nameof(Index)) + "#company-details");
        }
        catch (CompanyProfileConflictException ex) { Response.StatusCode = 409; ViewData["CompanyConflict"] = true; ModelState.AddModelError("CompanyEdit.Token", ex.Message); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 }) { Response.StatusCode = 422; ModelState.AddModelError("CompanyEdit.TaxId", "This tax identifier is already registered. Check it or contact support."); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company details save failed."); Response.StatusCode = 503; ModelState.AddModelError("CompanyEdit.Name", "Your changes could not be saved. Please try again."); }
        return await ShowAsync(null, form, ct);
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-password"), RequestSizeLimit(8192)]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "Password")] ChangePasswordRequest form, CancellationToken ct)
    {
        ViewData["PasswordOpen"] = true;
        if (ModelState.IsValid)
        {
            try
            {
                var properties = (await HttpContext.AuthenticateAsync()).Properties;
                var result = await profiles.ChangePasswordAsync(UserId, form, ct, "company", Stamp);
                if (result == PasswordChangeResult.AccountUnavailable) return NotFound();
                if (result == PasswordChangeResult.IncorrectPassword) ModelState.AddModelError("Password.CurrentPassword", "Your current password is incorrect.");
                else if (result == PasswordChangeResult.SamePassword) ModelState.AddModelError("Password.NewPassword", "Choose a password different from your current password.");
                else
                {
                    // Keep only the current session; the shared password service rotates the stamp and retires old devices/reset links.
                    var currentStamp = await accounts.Users.Where(u => u.Id == UserId && u.Role == "company" && u.Status == "active").Select(u => u.SecurityStamp).SingleAsync(ct);
                    var claims = User.Claims.Where(c => c.Type != "nexus_security_stamp").ToList(); claims.Add(new Claim("nexus_security_stamp", currentStamp));
                    await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)), properties);
                    TempData["CompanyProfileMessage"] = "Your password has been changed. Other sessions will be signed out.";
                    return Redirect(Url.Action(nameof(Index)) + "#account-security");
                }
            }
            catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company password change failed."); ModelState.AddModelError("Password.CurrentPassword", "Your password could not be changed. Please try again."); }
        }
        Response.StatusCode = 422;
        return await ShowAsync(null, null, ct);
    }

    [HttpGet]
    public async Task<IActionResult> Avatar(CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff"; Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        try { var page = await pages.LoadAsync(UserId, Stamp, ct); if (page is null) return NotFound(); var bytes = await profiles.GetAvatarAsync(UserId, ct); return bytes is null ? NotFound() : File(bytes, "image/png"); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company avatar unavailable."); return StatusCode(503); }
    }
    private async Task<IActionResult> ShowAsync(UpdateProfileRequest? personal, CompanyProfileEdit? company, CancellationToken ct)
    {
        try { var page = await pages.LoadAsync(UserId, Stamp, ct); if (page is null) return NotFound(); if (personal is not null) page.Personal = personal; if (company is not null) page.CompanyEdit = company; return View("Index", page); }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Company profile unavailable."); Response.StatusCode = 503; return View("Index", new CompanyProfilePage { LoadError = "Your company profile is temporarily unavailable. Please try again." }); }
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
