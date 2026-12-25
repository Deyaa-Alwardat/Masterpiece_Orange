using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[ApiController]
[Area("Payments")]
[Route("api/v1")]
public class LoyaltyApiController(LoyaltyService loyalty) : ControllerBase
{
    // Show offers publicly, with personalized availability for signed-in users.
    [HttpGet("offers")]
    public async Task<IActionResult> Offers(CancellationToken ct) =>
        Ok(await loyalty.GetOffersAsync(User.Identity?.IsAuthenticated == true ? CurrentUserId() : null, ct));

    // Load the signed-in member's points, offers, coupons and history.
    [HttpGet("pass"), Authorize(Roles = "user")]
    public async Task<ActionResult<PassSnapshotResponse>> Pass(CancellationToken ct) =>
        Ok(await loyalty.GetSnapshotAsync(CurrentUserId(), ct));

    // Check a coupon before the member submits payment.
    [HttpPost("offers/validate"), Authorize(Roles = "user"), EnableRateLimiting("coupon-validate")]
    public async Task<ActionResult<OfferValidationResponse>> Validate(ValidateOfferRequest request, CancellationToken ct)
    {
        try { return Ok(await loyalty.ValidateCodeAsync(CurrentUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
    }

    // Exchange points for a single-use personal coupon.
    [HttpPost("pass/redeem/{offerId:int}"), Authorize(Roles = "user"), EnableRateLimiting("loyalty-redeem")]
    public async Task<ActionResult<CouponResponse>> Redeem(int offerId, CancellationToken ct)
    {
        try { return Ok(await loyalty.RedeemAsync(CurrentUserId(), offerId, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
