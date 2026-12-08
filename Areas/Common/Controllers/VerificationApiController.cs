using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

[ApiController]
[Area("Common")]
[Authorize(Roles = "expert,owner,company")]
[Route("api/v1/verification")]
public class VerificationApiController(VerificationDocumentService verification) : ControllerBase
{
    // Show the signed-in account's latest verification request.
    [HttpGet("me")]
    public async Task<ActionResult<VerificationResponse>> Mine(CancellationToken ct)
    {
        var result = await verification.GetMineAsync(CurrentUserId(), ct);
        return result is null ? NotFound() : Ok(result);
    }

    // Upload private identity documents and submit the request for review.
    [HttpPost]
    [RequestSizeLimit(32 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 32 * 1024 * 1024)]
    public async Task<IActionResult> Submit([FromForm] SubmitVerificationRequest request, CancellationToken ct)
    {
        try { return StatusCode(StatusCodes.Status201Created, await verification.SubmitAsync(CurrentUserId(), request, ct)); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
        catch (DbUpdateException) { return Conflict(new { error = "A verification request is already pending." }); }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
