using System.Security.Claims;
using System.Security.Cryptography;
using Lib.Net.Http.WebPush;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), EnableRateLimiting("browser-push")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BrowserPushController(BrowserPushService push, IBrowserPushSender sender, ILogger<BrowserPushController> logger) : Controller
{
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024)]
    public Task<IActionResult> Enable(EnableBrowserPushRequest request, CancellationToken ct) => RunAsync(async () =>
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "The browser subscription is invalid. Reload the page and try again." });
        await push.EnableAsync(HttpContext, UserId, request, ct);
        TempData["SettingsMessage"] = "Browser notifications are enabled on this device.";
        return Json(new { ok = true });
    });

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024)]
    public Task<IActionResult> Disable(CancellationToken ct) => RunAsync(async () =>
    {
        await push.DisableAsync(HttpContext, UserId, ct);
        TempData["SettingsMessage"] = "Browser notifications are off on this device.";
        return Json(new { ok = true });
    });

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8 * 1024)]
    public Task<IActionResult> Test(CancellationToken ct) => RunAsync(async () =>
    {
        var device = await push.CurrentDeviceAsync(HttpContext, UserId, ct);
        if (device is null) return BadRequest(new { message = "Enable browser notifications on this device first." });
        try { await sender.SendAsync(push.Unprotect(device), device.Locale, null, ct, "company"); }
        catch (PushServiceClientException ex) when ((int)ex.StatusCode is 404 or 410)
        {
            await push.DisableDeviceAsync(device.Id, UserId, ct);
            return StatusCode(409, new { message = "This browser subscription expired. Turn it off and enable it again." });
        }
        return Json(new { ok = true, message = "Test sent. Check your device notifications. If it does not appear, check your browser and system notification settings." });
    });

    private async Task<IActionResult> RunAsync(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (DbUpdateConcurrencyException) { return StatusCode(409, new { message = "Your settings changed in another tab. Reload the latest settings before saving again." }); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (InvalidOperationException) { return StatusCode(409, new { message = "Browser notifications could not be updated. Reload the page and try again." }); }
        catch (Exception ex) when (ex is SqlException or DbUpdateException or HttpRequestException or PushServiceClientException or CryptographicException or TaskCanceledException)
        {
            // Provider exception text can contain a private endpoint. Log only its type.
            logger.LogWarning("Browser push request failed ({ErrorType}).", ex.GetType().Name);
            return StatusCode(503, new { message = "Browser notifications are temporarily unavailable. Please try again later." });
        }
    }
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
