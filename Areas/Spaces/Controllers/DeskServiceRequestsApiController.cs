using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Controllers;

[ApiController]
[Area("Spaces")]
[Authorize]
[Route("api/v1/service-requests")]
public class DeskServiceRequestsApiController(DeskServiceRequestService requests) : ControllerBase
{
    [HttpGet("mine"), Authorize(Roles = "user,company")]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestResponse>>> Mine(CancellationToken ct, [FromQuery] int? bookingId = null) =>
        Ok(await requests.GetMineAsync(CurrentUserId(), ct, User.IsInRole("user"), bookingId));

    [HttpPost, Authorize(Roles = "user,company"), ValidateAntiForgeryToken]
    public async Task<ActionResult<ServiceRequestResponse>> Create(CreateServiceRequest request, CancellationToken ct)
    {
        try { return StatusCode(StatusCodes.Status201Created, await requests.CreateAsync(CurrentUserId(), request, ct, User.IsInRole("user"))); }
        catch (InvalidOperationException exception) { return BadRequest(new { error = exception.Message }); }
    }

    [HttpGet("owner-queue"), Authorize(Roles = "owner,admin")]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestResponse>>> OwnerQueue(CancellationToken ct) =>
        Ok(await requests.GetOwnerQueueAsync(CurrentUserId(), User.IsInRole("admin"), ct));

    [HttpPut("{id:int}/status"), ValidateAntiForgeryToken, Authorize(Roles = "owner,admin")]
    public async Task<IActionResult> UpdateStatus(int id, UpdateServiceRequestStatus request, CancellationToken ct)
    {
        if (User.IsInRole("owner")) return Conflict(new { error = "Review service requests in /Owners/Bookings?tab=services before confirming an action." });
        try
        {
            var updated = await requests.UpdateStatusAsync(id, CurrentUserId(), User.IsInRole("admin"), request.Status, ct);
            return updated ? NoContent() : NotFound();
        }
        catch (InvalidOperationException exception) { return Conflict(new { error = exception.Message }); }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
