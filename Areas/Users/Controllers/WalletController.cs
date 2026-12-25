using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.Services;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Users.Controllers;

[Area("Users"), Authorize(Roles = "user")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WalletController(NexusDbContext db, SimulatedPaymentService payments, PaymentVerificationService verification, PayPalPaymentService paypal, PayPalOptions paypalOptions, JoPaccCliQService jopacc, IUserProfileService profiles, MemberBookingsService reservations,
    ILogger<WalletController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        try
        {
            page = Math.Clamp(page, 1, 10000);
            var transactions = await db.WalletTransactions.AsNoTracking().Where(x => x.UserId == UserId)
                .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Skip((page - 1) * 15).Take(16).ToListAsync(ct);
            var model = new MemberWalletPage
            {
                Page = page,
                HasNext = transactions.Count > 15,
                Transactions = transactions.Take(15).ToList(),
                Balance = await db.WalletTransactions.Where(x => x.UserId == UserId).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m,
                PayPalHistory = await db.Set<NEXUS_Masterpiece_Orange.Core.Entities.Payments.PayPalPayment>().AsNoTracking().Where(x => x.UserId == UserId).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(20).ToListAsync(ct),
                JoPaccHistory = await db.JoPaccTransactions.AsNoTracking().Where(x => x.UserId == UserId).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(20).ToListAsync(ct),
                Payments = await db.SimulatedPayments.AsNoTracking().Where(x => x.UserId == UserId).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Take(20).ToListAsync(ct)
            };
            return await PageAsync("Index", model, ct);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> AddFunds(int? reservationId, string kind = "spaces", CancellationToken ct = default)
    {
        if (!payments.Enabled && !paypalOptions.Enabled && !jopacc.Enabled) return NotFound();
        try
        {
            var model = new MemberWalletPage { Title = "Choose a payment method", Form = new() { ReservationId = reservationId, Kind = kind, Provider = paypalOptions.Enabled ? "paypal" : jopacc.Enabled ? "cliq" : "card" } };
            if (reservationId.HasValue)
            {
                if (kind is not ("spaces" or "sessions")) return NotFound();
                var page = await reservations.DetailsAsync(UserId, User.FindFirstValue("nexus_security_stamp") ?? "", reservationId.Value, kind, null, ct);
                if (page?.Item is null) return NotFound();
                if (!page.Item.CanPay) return RedirectToAction("Details", "Bookings", new { id = reservationId.Value, kind });
                model.Form.Amount = page.Item.Total;
                model.Balance = page.WalletBalance;
                if (kind == "spaces") ViewData["WorkspaceBooking"] = page;
                model.Purpose = "Pay for reservation " + (kind == "spaces" ? "B-" : "S-") + reservationId;
            }
            return await PageAsync("AddFunds", model, ct);
        }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Start(StartTestPayment form, CancellationToken ct)
    {
        if (!payments.Enabled && !paypalOptions.Enabled && !jopacc.Enabled) return NotFound();
        if (!ModelState.IsValid) return BadRequest("Choose a payment method and an amount from 1 to 2,000 JOD.");
        try
        {
            if (form.Provider == "paypal")
            {
                var providerPayment = await paypal.StartAsync(UserId, Stamp, form, ct);
                return RedirectToAction("Checkout", "PayPal", new { id = providerPayment.Id });
            }
            if (form.Provider == "cliq" && jopacc.Enabled)
            {
                var alias = string.IsNullOrWhiteSpace(form.DebtorAlias) ? "0790000000" : form.DebtorAlias.Trim();
                var cliqTx = await jopacc.InitiateAsync(UserId, Stamp, form.RequestId, alias, form.Amount, form.ReservationId, form.Kind, null, null, ct);
                return RedirectToAction("Checkout", "JoPacc", new { area = "Payments", id = cliqTx.Id });
            }
            var result = await payments.StartAsync(UserId, form, ct);
            return RedirectToAction(nameof(Checkout), new { id = result.Id });
        }
        catch (Exception ex) when (ex is PaymentSimulationException or PayPalException or JoPaccException or ValidationException)
        { TempData["WalletError"] = ex.Message; return RedirectToAction(nameof(AddFunds), new { form.ReservationId, form.Kind }); }
        catch (Exception ex) when (DatabaseError(ex)) { return ActionFailed(ex); }
    }

    [HttpGet]
    public async Task<IActionResult> Checkout(int id, CancellationToken ct)
    {
        if (!payments.Enabled && Request.Query["download"]!="pdf") return NotFound();
        try
        {
            var result = await payments.ReadAsync(UserId, id, ct);
            if (result is null) return NotFound();
            if(Request.Query["download"]=="pdf")
            {
                if(result.Status=="pending")return NotFound();
                var profile=await profiles.GetProfileAsync(UserId,ct);
                var purpose=result.BookingId.HasValue?"Workspace reservation B-"+result.BookingId:result.ConsultationId.HasValue?"Expert session S-"+result.ConsultationId:"Wallet top-up";
                var facts=new List<(string Label,string Value)>{("Payment record","PAY-"+result.Id),("Method",MemberWalletPage.ProviderName(result.Provider)),("Purpose",purpose),("Created",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(result.CreatedAt))};
                if(result.CompletedAt.HasValue)facts.Add(("Completed",NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.JordanDate(result.CompletedAt)));
                var bytes=NEXUS_Masterpiece_Orange.Areas.Common.Services.NexusInvoicePdf.Create("Payment record","PAY-"+result.Id,profile?.Name??"NEXUS member",result.Status,facts,new List<(string Label,decimal Amount)>{(purpose,result.Amount)},result.Amount,"JOD","Recorded simulation payment. This document is not evidence of an external transfer.");
                return File(bytes,"application/pdf",$"NEXUS-Payment-{result.Id}.pdf");
            }
            return await PageAsync("Checkout", new MemberWalletPage { Title = result.Status == "pending" ? "Confirm your payment" : "Payment result", Subtitle = result.Status == "pending" ? "Review your method and amount before confirming." : "Your payment status and receipt in one place.", Payment = result, Verification = await verification.ViewAsync(UserId, Stamp, result, ct) }, ct);
        }
        catch (PaymentSimulationException) { return NotFound(); }
        catch (Exception ex) when (DatabaseError(ex)) { return Unavailable(ex); }
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("payment-issue"), RequestSizeLimit(8192)]
    public Task<IActionResult> Details(DemoPaymentDetails form, CancellationToken ct) => PaymentAction(form.Id, () => verification.IssueAsync(UserId, Stamp, form, ct));
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("payment-issue"), RequestSizeLimit(4096)]
    public Task<IActionResult> Resend(DemoPaymentCommand form, CancellationToken ct) => PaymentAction(form.Id, () => verification.ResendAsync(UserId, Stamp, form, ct));
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public Task<IActionResult> ChangeDetails(DemoPaymentCommand form, CancellationToken ct) => PaymentAction(form.Id, () => verification.ChangeDetailsAsync(UserId, Stamp, form, ct));
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public Task<IActionResult> Cancel(DemoPaymentCommand form, CancellationToken ct) => PaymentAction(form.Id, () => verification.CancelAsync(UserId, Stamp, form.Id, ct));
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("payment-code"), RequestSizeLimit(4096)]
    public Task<IActionResult> Verify(DemoPaymentCode form, CancellationToken ct) => PaymentAction(form.Id, async () =>
    {
        var error = await verification.VerifyAsync(UserId, Stamp, form, ct); if (error is not null) TempData["WalletError"] = error;
    });
    // Old clients cannot bypass verification by posting a successful outcome.
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-payments"), RequestSizeLimit(4096)]
    public IActionResult Complete() => StatusCode(409, "Payment verification is required. Refresh checkout to continue.");
    private async Task<IActionResult> PaymentAction(int id, Func<Task> action)
    {
        if (!payments.Enabled) return NotFound();
        if (!ModelState.IsValid) { TempData["WalletError"] = "Check your demo payment details and try again. Payment fields have been cleared."; return RedirectToAction(nameof(Checkout), new { id }); }
        try { await action(); }
        catch (Exception ex) when (ex is PaymentSimulationException or ValidationException or BookingRuleException) { TempData["WalletError"] = ex.Message; }
        catch (InvalidOperationException ex) when (!DatabaseError(ex)) { TempData["WalletError"] = "This reservation changed. Return to My bookings and start a new checkout."; }
        catch (Exception ex) when (DatabaseError(ex)) { return ActionFailed(ex); }
        return RedirectToAction(nameof(Checkout), new { id });
    }
    private string Stamp => User.FindFirstValue("nexus_security_stamp") ?? "";

    private async Task<IActionResult> PageAsync(string view, MemberWalletPage page, CancellationToken ct)
    {
        page.Profile = await profiles.GetProfileAsync(UserId, ct);
        page.SimulationEnabled = payments.Enabled;
        page.JoPaccEnabled = jopacc.Enabled;
        page.PayPalEnabled = paypalOptions.Enabled; page.PayPalReady = paypalOptions.Ready; page.PayPalSandbox = paypalOptions.Sandbox;
        return View(view, page);
    }
    private IActionResult ActionFailed(Exception ex)
    {
        logger.LogWarning(ex, "Test payment could not be confirmed.");
        TempData["WalletError"] = "We couldn't confirm the result. Check your wallet and payment history before trying again.";
        return RedirectToAction(nameof(Index));
    }
    private IActionResult Unavailable(Exception ex)
    {
        logger.LogError(ex, "Member wallet could not be loaded.");
        Response.StatusCode = 503;
        return View("Unavailable", new MemberWalletPage { LoadError = "We can't load your wallet right now. Please try again in a moment." });
    }
    private static bool DatabaseError(Exception ex) => ex is SqlException or DbUpdateException || ex.GetBaseException() is SqlException;
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
