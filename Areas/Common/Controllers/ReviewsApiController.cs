using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

[ApiController]
[Route("api/v1/reviews")]
public class ReviewsApiController(UserReviewService reviews) : ControllerBase
{
    [HttpGet("spaces/{spaceId:int}")]
    public async Task<ActionResult<IReadOnlyList<ReviewResponse>>> SpaceReviews(int spaceId, CancellationToken ct) =>
        Ok(await reviews.ForSpaceAsync(spaceId, ct));

    [HttpGet("experts/{expertId:int}")]
    public async Task<ActionResult<IReadOnlyList<ReviewResponse>>> ExpertReviews(int expertId, CancellationToken ct) =>
        Ok(await reviews.ForExpertAsync(expertId, ct));

    [HttpPost, Authorize(Roles = "user"), EnableRateLimiting("review-create")]
    public async Task<IActionResult> Create(CreateReviewRequest request, CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Feedback to review your company reservations." });
        try
        {
            var created = await reviews.CreateAsync(CurrentUserId(), request, ct);
            return created ? StatusCode(StatusCodes.Status201Created) : NotFound();
        }
        catch (InvalidOperationException exception) { return Conflict(new { error = exception.Message }); }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException) { return Conflict(new { error = "This item has already been reviewed." }); }
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
