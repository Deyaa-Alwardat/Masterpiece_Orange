using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Consultations.Controllers;

[ApiController]
[AutoValidateAntiforgeryToken]
[Area("Consultations")]
[Authorize(Roles = "user,company,expert,admin")]
[Route("api/v1/consultations")]
public class ConsultationsApiController(ConsultationWorkflowService consultations) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<ConsultationResponse>>> Mine(CancellationToken ct) =>
        Ok(await consultations.GetMineAsync(CurrentUserId(), ct));

    [HttpPost, Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("member-booking-actions"), RequestSizeLimit(8192)]
    public async Task<ActionResult<ConsultationResponse>> Create(CreateConsultationRequest request, CancellationToken ct)
    {
        try { return StatusCode(StatusCodes.Status201Created, await consultations.CreateAsync(CurrentUserId(), request, ct)); }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { error = "This expert time slot is no longer available." }); }
    }

    [HttpGet("expert-queue"), Authorize(Roles = "expert,admin")]
    public async Task<ActionResult<IReadOnlyList<ConsultationResponse>>> ExpertQueue(CancellationToken ct) =>
        Ok(await consultations.GetExpertQueueAsync(CurrentUserId(), User.IsInRole("admin"), ct));

    [HttpPost("{id:int}/approve"), Authorize(Roles = "expert,admin")]
    public Task<ActionResult<ConsultationResponse>> Approve(int id, CancellationToken ct) => Decide(id, true, ct);

    [HttpPost("{id:int}/decline"), Authorize(Roles = "expert,admin")]
    public Task<ActionResult<ConsultationResponse>> Decline(int id, CancellationToken ct) => Decide(id, false, ct);

    [HttpPost("{id:int}/pay"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("member-booking-actions")]
    public async Task<ActionResult<ConsultationResponse>> Pay(int id, [FromQuery] string? couponCode, CancellationToken ct)
    {
        try
        {
            var item = await consultations.PayAsync(id, CurrentUserId(), ct, couponCode);
            return item is null ? NotFound() : Ok(item);
        }
        catch (InvalidOperationException exception) { return Conflict(new { error = exception.Message }); }
    }

    [HttpPost("{id:int}/cancel"), Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("member-booking-actions")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return Conflict(new { error = "Review this reservation in /Admin/Management before confirming an action." });
        if (User.IsInRole("company")) return Conflict(new { error = "Review this reservation in /Companies/Bookings before confirming cancellation." });
        try { return await consultations.CancelAsync(id, CurrentUserId(), User.FindFirstValue(ClaimTypes.Role)!, ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException exception) { return Conflict(new { error = exception.Message }); }
    }

    // Mark an ended expert session as a no-show.
    [HttpPost("{id:int}/no-show"), Authorize(Roles = "expert,admin")]
    public async Task<IActionResult> NoShow(int id, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return Conflict(new { error = "Review this reservation in /Admin/Management before confirming an action." });
        try { return await consultations.MarkNoShowAsync(id, CurrentUserId(), User.IsInRole("admin"), ct) ? NoContent() : NotFound(); }
        catch (InvalidOperationException ex) { return Conflict(new { error = ex.Message }); }
    }

    private async Task<ActionResult<ConsultationResponse>> Decide(int id, bool approve, CancellationToken ct)
    {
        if (User.IsInRole("admin")) return Conflict(new { error = "Review this reservation in /Admin/Management before confirming an action." });
        var item = await consultations.DecideAsync(id, CurrentUserId(), User.IsInRole("admin"), approve, ct);
        return item is null ? NotFound() : Ok(item);
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
