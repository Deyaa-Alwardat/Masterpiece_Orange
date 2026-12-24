using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Controllers;

[Area("Owners"), Authorize(Roles = "owner"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FinancialsController(ProviderFinancialService wallet, ILogger<FinancialsController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";
    private bool Partial => Request.Headers["X-Nexus-Partial"] == "payout";

    [HttpGet]
    public async Task<IActionResult> Index(string? tab, string? status, string? q, int page = 1, CancellationToken ct = default)
    {
        try { if(Request.Query["download"]=="pdf"){var reference=Request.Query["reference"].ToString();var bytes=await wallet.EarningPdfAsync(UserId,Stamp,reference,ct,"owner");return bytes is null?NotFound():File(bytes,"application/pdf","NEXUS-Earnings.pdf");} var model = await wallet.LoadAsync(UserId, tab, status, q, page, ct, "owner"); return model is null ? Forbid() : View("~/Views/Shared/ProviderFinancials/Index.cshtml", model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpGet, ActionName("Request")]
    public async Task<IActionResult> RequestPayout(CancellationToken ct)
    {
        try { var model = await wallet.LoadAsync(UserId, null, null, null, 1, ct, "owner"); return model is null ? Forbid() : View("~/Views/Shared/ProviderFinancials/Request.cshtml", model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("provider-payout"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Review(ProviderPayoutDraft form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) return await EditErrorAsync(form, "Check your payout amount and method before continuing.", ct);
            var model = await wallet.ReviewAsync(UserId, Stamp, form, ct, "owner");
            if (model is null) return Forbid();
            return Partial ? PartialView("~/Views/Shared/ProviderFinancials/_Flow.cshtml", model.Flow) : View("~/Views/Shared/ProviderFinancials/Request.cshtml", model);
        }
        catch (InvalidOperationException ex) { return await EditErrorAsync(form, ex.Message, ct); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("provider-payout"), RequestSizeLimit(16384)]
    public async Task<IActionResult> Confirm(ProviderPayoutConfirmation form, CancellationToken ct)
    {
        try
        {
            if (!ModelState.IsValid) throw new InvalidOperationException("The payout review expired or changed. Review your request again.");
            await wallet.ConfirmAsync(UserId, Stamp, form.Token, ct, "owner");
            TempData["PayoutNotice"] = "Payout request recorded. No real money was transferred.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["PayoutError"] = ex.Message.StartsWith("You can withdraw up to", StringComparison.Ordinal)
                ? "Your available earnings changed. Check the balance and review the request again."
                : ex.Message.StartsWith("The minimum payout is", StringComparison.Ordinal)
                    ? "The minimum payout changed. Check the latest minimum and review again." : ex.Message;
        }
        catch (Exception ex) when (DatabaseError(ex)) { logger.LogWarning(ex, "Owner payout could not be confirmed."); TempData["PayoutError"] = "We could not confirm the result. Check payout history before trying again."; }
        return RedirectToAction(nameof(Index), new { tab = "payouts" });
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, bool partial = false, CancellationToken ct = default)
    {
        try { var model = await wallet.DetailsAsync(UserId, id, ct, "owner"); if (model is null) return NotFound(); if(Request.Query["download"]=="pdf"){if(model.Selected is null)return NotFound();return File(ProviderFinancialService.PayoutPdf(model),"application/pdf",$"NEXUS-Payout-{model.Selected.Id}.pdf");} return partial ? PartialView("~/Views/Shared/ProviderFinancials/_Details.cshtml", model) : View("~/Views/Shared/ProviderFinancials/Details.cshtml", model); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex, partial); }
    }
    private async Task<IActionResult> EditErrorAsync(ProviderPayoutDraft form, string error, CancellationToken ct)
    {
        try
        {
            var model = await wallet.LoadAsync(UserId, null, null, null, 1, ct, "owner");
            if (model is null) return Forbid();
            model.Flow.Draft = form; model.Flow.Error = error; Response.StatusCode = 422;
            return Partial ? PartialView("~/Views/Shared/ProviderFinancials/_Flow.cshtml", model.Flow) : View("~/Views/Shared/ProviderFinancials/Request.cshtml", model);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }
    private IActionResult Unavailable(Exception ex, bool partial = false)
    {
        logger.LogWarning(ex, "Owner earnings unavailable."); Response.StatusCode = 503;
        var model = new ProviderFinancialPage { ProviderRole = "owner", LoadError = "Earnings are temporarily unavailable. Please try again." };
        return partial ? PartialView("~/Views/Shared/ProviderFinancials/_Details.cshtml", model) : View("~/Views/Shared/ProviderFinancials/Index.cshtml", model);
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
