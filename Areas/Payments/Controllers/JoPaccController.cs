using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Payments;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[Area("Payments"), Authorize(Roles = "user,company")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JoPaccController(JoPaccCliQService cliq, JoPaccCliQOptions options, ILogger<JoPaccController> logger) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    public sealed class StartJoPaccRequest
    {
        public Guid RequestId { get; set; } = Guid.NewGuid();
        [Required, StringLength(60, MinimumLength = 3)]
        public string DebtorAlias { get; set; } = "0790000000";
        [Range(typeof(decimal), "1", "2000")]
        public decimal Amount { get; set; } = 25m;
        [Range(1, int.MaxValue)] public int? ReservationId { get; set; }
        [RegularExpression("^(spaces|sessions)$")] public string Kind { get; set; } = "spaces";
        [Range(1, int.MaxValue)] public int? InvoiceId { get; set; }
        [StringLength(30)] public string? PlanCode { get; set; }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Start(StartJoPaccRequest form, CancellationToken ct)
    {
        if (!cliq.Enabled) return NotFound();
        if (!ModelState.IsValid)
        {
            TempData["JoPaccError"] = "Enter a valid CliQ alias or mobile number and an amount between 1 and 2,000 JOD.";
            return RedirectBack(form);
        }

        try
        {
            var tx = await cliq.InitiateAsync(
                UserId, Stamp, form.RequestId, form.DebtorAlias, form.Amount,
                form.ReservationId, form.Kind, form.InvoiceId, form.PlanCode, ct);
            return RedirectToAction(nameof(Checkout), new { id = tx.Id });
        }
        catch (JoPaccException ex)
        {
            TempData["JoPaccError"] = ex.Message;
            return RedirectBack(form);
        }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            logger.LogWarning(ex, "JoPACC CliQ initiation failed due to database error.");
            TempData["JoPaccError"] = "Database temporarily unavailable. Please try again.";
            return RedirectBack(form);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Checkout(int id, CancellationToken ct)
    {
        if (!cliq.Enabled) return NotFound();
        var tx = await cliq.GetAsync(id, UserId, ct);
        if (tx is null) return NotFound();
        ViewData["JoPaccMode"] = options.EffectiveMode;
        ViewData["JoPaccCreditorIban"] = options.CreditorIban;
        ViewData["JoPaccCreditorAlias"] = options.CreditorAlias;
        return View(tx);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("payment-code"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Confirm(int id, CancellationToken ct)
    {
        if (!cliq.Enabled) return NotFound();
        try
        {
            var tx = await cliq.ConfirmAsync(id, UserId, Stamp, ct);
            if (tx is null) return NotFound();
            if (tx.Status == "pending")
                TempData["JoPaccNotice"] = "JoPACC Sandbox still reports this payment as Pending (PDNG). Check status again after authorizing.";
            else if (tx.Status == "failed")
                TempData["JoPaccError"] = tx.ErrorMessage ?? "JoPACC Sandbox declined the payment.";
        }
        catch (JoPaccException ex)
        {
            TempData["JoPaccError"] = ex.Message;
        }
        catch (Exception ex) when (IsDatabaseError(ex))
        {
            logger.LogWarning(ex, "JoPACC CliQ confirmation failed due to database error.");
            TempData["JoPaccError"] = "Could not verify the transaction right now. Check status again before retrying.";
        }
        return RedirectToAction(nameof(Checkout), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        if (!cliq.Enabled) return NotFound();
        await cliq.CancelAsync(id, UserId, ct);
        return RedirectToAction(nameof(Checkout), new { id });
    }

    private IActionResult RedirectBack(StartJoPaccRequest form)
    {
        if (form.InvoiceId.HasValue)
            return RedirectToAction("Invoice", "Organisation", new { area = "Companies", id = form.InvoiceId.Value });
        if (!string.IsNullOrWhiteSpace(form.PlanCode))
            return RedirectToAction("Index", "Subscriptions", new { area = "Payments" });
        return RedirectToAction("AddFunds", "Wallet", new { area = "Users", reservationId = form.ReservationId, kind = form.Kind });
    }

    private static bool IsDatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
}
