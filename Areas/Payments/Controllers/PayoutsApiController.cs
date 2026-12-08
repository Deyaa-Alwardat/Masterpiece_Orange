using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[ApiController]
[Authorize(Roles = "owner,expert")]
[Area("Payments")]
[Route("api/v1")]
public class PayoutsApiController(PayoutService payouts) : ControllerBase
{
    [HttpGet("earnings")]
    public async Task<ActionResult<EarningsResponse>> Earnings(CancellationToken ct) =>
        Ok(await payouts.GetMineAsync(CurrentUserId(), User.FindFirstValue(ClaimTypes.Role)!, ct));

    [HttpPost("payouts"), ValidateAntiForgeryToken, EnableRateLimiting("provider-payout"), RequestSizeLimit(4096)]
    public ActionResult<PayoutResponse> RequestPayout(RequestPayoutRequest request, CancellationToken ct)
    {
        // Both provider roles now use the reviewed MVC confirmation flow.
        return Conflict(new { error = "Review and confirm payout requests from your financial page." });
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
