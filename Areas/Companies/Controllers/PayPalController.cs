using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Companies.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.Controllers;

[Area("Companies"), Authorize(Roles = "company"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayPalController(CompanyPayPalSandboxService payment, CompanyOrganisationService organisation, ILogger<PayPalController> logger) : Controller
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-settings"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Start(int id, CancellationToken ct)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        try
        {
            var item = await payment.StartAsync(Actor, Stamp, id, ct);
            return RedirectToAction(nameof(Checkout), new { id = item.Id });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (PayPalException ex) { TempData["OrganisationError"] = ex.Message; }
        catch (Exception ex) when (Unavailable(ex)) { Log(ex); TempData["OrganisationError"] = "PayPal Sandbox checkout is unavailable. Review the invoice before retrying."; }
        return RedirectToAction("Invoice", "Organisation", new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Checkout(Guid id, CancellationToken ct)
    {
        if (!payment.Enabled) return NotFound();
        try
        {
            var item = await payment.ReadAsync(Actor, Stamp, id, ct);
            if (item?.CompanyInvoiceId is not int invoiceId) return NotFound();
            var model = await organisation.InvoiceAsync(Actor, Stamp, invoiceId, ct);
            if (model is null) return NotFound();
            model.PayPalPayment = item;
            model.PayPalClientId = payment.ClientId;
            return View(model);
        }
        catch (PayPalException ex) { return Conflict(ex.Message); }
        catch (Exception ex) when (Unavailable(ex)) { Log(ex); return StatusCode(503); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-settings"), RequestSizeLimit(4096)]
    public Task<IActionResult> CreateOrder(Guid id, CancellationToken ct) =>
        ApiAsync(async () => new { orderId = await payment.CreateOrderAsync(Actor, Stamp, id, ct) });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-settings"), RequestSizeLimit(4096)]
    public Task<IActionResult> Capture(Guid id, CancellationToken ct) => ApiAsync(async () =>
    {
        await payment.ConfirmAsync(Actor, Stamp, id, true, ct);
        return new { url = Url.Action(nameof(Checkout), new { id }) };
    });

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("company-settings"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Check(Guid id, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            if(Request.Form["abandon"]=="true")
            {
                var invoiceId=await payment.AbandonUnstartedAsync(Actor,Stamp,id,ct);
                return RedirectToAction("Invoice","Organisation",new {id=invoiceId});
            }
            await payment.ConfirmAsync(Actor, Stamp, id, false, ct);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (PayPalException ex) { TempData["OrganisationError"] = ex.Message; }
        catch (Exception ex) when (Unavailable(ex)) { Log(ex); TempData["OrganisationError"] = "Status could not be checked. Do not start another checkout yet."; }
        return RedirectToAction(nameof(Checkout), new { id });
    }

    private async Task<IActionResult> ApiAsync(Func<Task<object>> action)
    {
        if (!ModelState.IsValid) return BadRequest(new { error = "Invalid checkout reference." });
        try { return Json(await action()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (PayPalException ex) { return Conflict(new { error = ex.Message, retryFunding = ex.FundingDeclined }); }
        catch (Exception ex) when (Unavailable(ex)) { Log(ex); return StatusCode(503, new { error = "Use Check payment status before trying again." }); }
    }

    private static bool Unavailable(Exception ex) => ex is HttpRequestException or TaskCanceledException or DbUpdateException or
        Microsoft.Data.SqlClient.SqlException or System.Text.Json.JsonException;
    private void Log(Exception ex) => logger.LogWarning("Company PayPal Sandbox request temporarily unavailable: {ErrorType}.", ex.GetType().Name);
}
