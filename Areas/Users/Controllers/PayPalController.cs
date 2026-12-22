using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayPalController(PayPalPaymentService payments, PayPalOptions options, IUserProfileService profiles, ILogger<PayPalController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpGet]
    public async Task<IActionResult> Checkout(Guid id, CancellationToken ct)
    {
        if (!options.Enabled) return NotFound();
        var payment = await payments.ReadAsync(UserId, Stamp, id, ct);
        if (payment is null) return NotFound();
        return View(new MemberWalletPage { Title = "PayPal checkout", Subtitle = "Review your amount and pay securely with PayPal.",
            Profile = await profiles.GetProfileAsync(UserId, ct), PayPal = payment, PayPalEnabled = options.Enabled, PayPalReady = options.Ready && options.Mode == payment.Environment && options.MerchantId == payment.MerchantId,
            PayPalSandbox = payment.Environment == "Sandbox", PayPalClientId = options.ClientId });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public Task<IActionResult> CreateOrder(Guid id, CancellationToken ct) => ApiAsync(async () => new { orderId = await payments.CreateOrderAsync(UserId, Stamp, id, ct) });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public Task<IActionResult> Capture(Guid id, CancellationToken ct) => ApiAsync(async () =>
    {
        await payments.ConfirmAsync(UserId, Stamp, id, true, ct);
        return new { url = Url.Action(nameof(Checkout), new { id }) };
    });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Check(Guid id, CancellationToken ct)
    {
        try { await payments.ConfirmAsync(UserId, Stamp, id, false, ct); }
        catch (PayPalException ex) { TempData["WalletError"] = ex.Message; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or DbUpdateException)
        { logger.LogWarning("PayPal reconciliation unavailable for {CheckoutId}; {ErrorType}", id, ex.GetType().Name); TempData["WalletError"] = "We couldn't confirm payment yet. Check again before starting another checkout."; }
        return RedirectToAction(nameof(Checkout), new { id });
    }

    private async Task<IActionResult> ApiAsync(Func<Task<object>> action)
    {
        if (!ModelState.IsValid) return BadRequest(new { error = "Invalid checkout reference." });
        try { return Json(await action()); }
        catch (PayPalException ex) { return Conflict(new { error = ex.Message }); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or DbUpdateException or System.Text.Json.JsonException)
        { logger.LogWarning("PayPal request unavailable: {ErrorType}", ex.GetType().Name); return StatusCode(503, new { error = "We couldn't confirm the result. Use Check payment status before starting another checkout." }); }
    }
}
