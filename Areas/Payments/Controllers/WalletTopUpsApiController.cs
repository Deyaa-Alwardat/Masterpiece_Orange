using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.Controllers;

[ApiController]
[Area("Payments")]
[Authorize(Roles = "user")]
[Route("api/v1/wallet/top-ups")]
public class WalletTopUpsApiController(WalletTopUpService topUps) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<WalletTopUpResponse>>> Mine(CancellationToken ct) =>
        Ok(await topUps.MineAsync(CurrentUserId(), ct));

    [HttpPost, EnableRateLimiting("wallet-topup")]
    public async Task<ActionResult<WalletTopUpResponse>> RequestTopUp(CreateWalletTopUpRequest request, CancellationToken ct)
    {
        try
        {
            var result = await topUps.RequestAsync(CurrentUserId(), request, ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (InvalidOperationException e) { return BadRequest(new { error = e.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { error = "This transfer reference has already been submitted." }); }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
