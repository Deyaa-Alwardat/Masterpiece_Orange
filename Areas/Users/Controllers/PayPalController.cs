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
        if(Request.Query["download"]=="pdf")
        {
            if(payment.Status!="completed")return NotFound();
            var profile=await profiles.GetProfileAsync(UserId,ct);
            var purpose=payment.BookingId.HasValue?"Workspace reservation funding B-"+payment.BookingId:payment.ConsultationId.HasValue?"Expert session funding S-"+payment.ConsultationId:"Wallet top-up";
            var facts=new List<(string Label,string Value)>{("Method","PayPal "+payment.Environment),("Purpose",purpose),("Verified on",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(payment.CompletedAt)),("Wallet credit",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(payment.AmountJod)),("Provider amount",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Money(payment.AmountUsd,"USD"))};
            if(payment.CaptureId is not null)facts.Add(("PayPal reference",payment.CaptureId));
            var bytes=NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("PayPal payment receipt",payment.Id.ToString("N")[..12],profile?.Name??"NEXUS member","Verified ("+payment.Environment+")",facts,new List<(string Label,decimal Amount)>{(purpose,payment.AmountUsd)},payment.AmountUsd,"USD","Wallet funding record; a reservation is confirmed separately when the wallet payment is recorded.");
            return File(bytes,"application/pdf",$"NEXUS-PayPal-{payment.Id:N}.pdf");
        }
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

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public async Task<IActionResult> ChangeMethod(Guid id, CancellationToken ct)
    {
        if (!ModelState.IsValid || id == Guid.Empty) return BadRequest();
        try
        {
            var payment = await payments.AbandonAsync(UserId, Stamp, id, ct);
            return RedirectToAction("AddFunds", "Wallet", new { reservationId = payment.BookingId ?? payment.ConsultationId, kind = payment.BookingId.HasValue ? "spaces" : "sessions" });
        }
        catch (PayPalException ex) { TempData["WalletError"] = ex.Message; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or DbUpdateException or System.Text.Json.JsonException)
        { logger.LogWarning("PayPal method change unavailable: {ErrorType}", ex.GetType().Name); TempData["WalletError"] = "PayPal status could not be verified. Do not start another checkout yet."; }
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
