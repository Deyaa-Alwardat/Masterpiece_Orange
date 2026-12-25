using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Admin.Services;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Controllers;

[ApiController]
[Area("Admin")]
[Authorize(Roles = "admin")]
[Route("api/v1/admin")]
public class AdminApiController(AdminManagementService admin, NEXUS_Masterpiece_Orange.Areas.Payments.Services.WalletTopUpService topUps, NEXUS_Masterpiece_Orange.Areas.Payments.Services.CompanyInvoiceService invoices, SupportTicketManagementService tickets, NEXUS_Masterpiece_Orange.Areas.Payments.Services.SubscriptionService subscriptions, AdminSettingsService settings, NEXUS_Masterpiece_Orange.Areas.Payments.Services.PayoutService payouts, NEXUS_Masterpiece_Orange.Areas.Payments.Services.LoyaltyService loyalty, AdminOverviewService overview) : ControllerBase
{
    // Load counts, paid turnover and recent audit activity for the admin dashboard.
    [HttpGet("dashboard")]
    public async Task<ActionResult<AdminDashboardResponse>> Dashboard(CancellationToken ct) =>
        Ok(await overview.GetDashboardAsync(ct));

    // List paid transactions and their platform revenue share.
    [HttpGet("financials")]
    public async Task<ActionResult<IReadOnlyList<AdminFinanceRow>>> Financials(CancellationToken ct) =>
        Ok(await overview.GetFinancialsAsync(ct));

    // List all offers for the admin catalog.
    [HttpGet("offers")]
    public async Task<IActionResult> GetOffers(CancellationToken ct) => Ok(await loyalty.GetAdminOffersAsync(ct));

    // Add a new offer to the database catalog.
    [HttpPost("offers"), EnableRateLimiting("admin-api-write")]
    public async Task<IActionResult> CreateOffer(NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.SaveOfferRequest request, CancellationToken ct)
    {
        try { await loyalty.SaveOfferAsync(null, request, ct); return StatusCode(StatusCodes.Status201Created); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    // Update offer terms without editing code or the database schema.
    [HttpPut("offers/{id:int}"), EnableRateLimiting("admin-api-write")]
    public async Task<IActionResult> UpdateOffer(int id, NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.SaveOfferRequest request, CancellationToken ct)
    {
        try { await loyalty.SaveOfferAsync(id, request, ct); return NoContent(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("approvals")]
    public async Task<ActionResult<IReadOnlyList<AdminApprovalResponse>>> GetApprovals(CancellationToken cancellationToken)
    {
        return Ok(await admin.GetApprovalsAsync(cancellationToken));
    }

    [HttpPost("approvals/{requestId:int}/decision")]
    public IActionResult DecideApproval(int requestId) => Conflict(new { error = "Review application decisions in /Admin/Approvals before confirming." });

    [HttpGet("approvals/documents/{documentId:int}")]
    public IActionResult GetApprovalDocument(int documentId) => Redirect($"/Admin/Approvals/Document/{documentId}");

    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<AdminUserResponse>>> GetUsers([FromQuery] string? search, CancellationToken cancellationToken)
    {
        return Ok(await admin.SearchUsersAsync(search, cancellationToken));
    }

    [HttpPut("users/{userId:int}")]
    public IActionResult UpdateAccount(int userId) => Conflict(new { error = "Review account changes in /Admin/Management before confirming." });

    [HttpGet("wallet-top-ups")]
    public async Task<ActionResult<IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.WalletTopUpResponse>>> GetWalletTopUps(CancellationToken cancellationToken) =>
        Ok(await topUps.PendingAsync(cancellationToken));

    [HttpPost("wallet-top-ups/{id:int}/decision")]
    public IActionResult DecideWalletTopUp(int id) => Conflict(new { error = "Review financial decisions in /Admin/Financials before confirming." });

    [HttpGet("invoice-transfers")]
    public async Task<ActionResult<IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.InvoiceTransferResponse>>> GetInvoiceTransfers(CancellationToken cancellationToken) =>
        Ok(await invoices.PendingTransfersAsync(cancellationToken));

    [HttpPost("invoice-transfers/{attemptId:int}/decision")]
    public IActionResult DecideInvoiceTransfer(int attemptId) => Conflict(new { error = "Review financial decisions in /Admin/Financials before confirming." });

    [HttpGet("support/tickets")]
    public async Task<ActionResult<IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Common.ViewModels.SupportTicketResponse>>> GetSupportTickets(CancellationToken cancellationToken) =>
        Ok(await tickets.GetOpenAsync(cancellationToken));

    [HttpPut("support/tickets/{ticketId:int}"), EnableRateLimiting("admin-api-write")]
    public async Task<IActionResult> RespondToSupportTicket(int ticketId, NEXUS_Masterpiece_Orange.Areas.Common.ViewModels.RespondSupportTicketRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await tickets.RespondAsync(ticketId, CurrentUserId(), request, cancellationToken);
            return updated ? NoContent() : NotFound();
        }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
    }

    [HttpGet("subscription-plans")]
    public async Task<ActionResult<IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.SubscriptionPlanResponse>>> GetSubscriptionPlans(CancellationToken cancellationToken) =>
        Ok(await subscriptions.GetPlansAsync(activeOnly: false, cancellationToken));

    [HttpPut("subscription-plans/{code}"), EnableRateLimiting("admin-api-write")]
    public async Task<IActionResult> SaveSubscriptionPlan(string code, NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.SaveSubscriptionPlanRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await subscriptions.SavePlanAsync(code, request, cancellationToken);
            return NoContent();
        }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
    }

    [HttpGet("settings")]
    public async Task<ActionResult<IReadOnlyList<SettingResponse>>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await settings.GetAllAsync(cancellationToken));

    [HttpPut("settings/{name}")]
    public IActionResult SaveSetting(string name) => Conflict(new { error="Review platform settings in /Admin/Settings before confirming." });

    [HttpGet("payouts")]
    public async Task<ActionResult<IReadOnlyList<NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels.PayoutResponse>>> GetPayouts(CancellationToken cancellationToken) =>
        Ok(await payouts.GetAllAsync(cancellationToken));

    [HttpPost("payouts/{payoutId:int}/decision"), ValidateAntiForgeryToken]
    public IActionResult DecidePayout(int payoutId) => Conflict(new { error = "Review financial decisions in /Admin/Financials before confirming." });

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
