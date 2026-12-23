using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Interfaces;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Controllers;

[ApiController]
[Area("AI")]
[Authorize(Roles = "user,company")]
[Route("api/v1/ai/matches")]
public class AiMatchingApiController(IAiMatchingService matches) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AiMatchResponse>> Create(AiMatchRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt) && string.IsNullOrWhiteSpace(request.City) &&
            string.IsNullOrWhiteSpace(request.Area) && !request.MaxPrice.HasValue)
            return BadRequest(new { error = "Add a search phrase, location or budget to find a match." });

        if(request.Kind=="expert")return Conflict(new { error="Use the expert directory matching flow so specialty evidence and ranking are consistent.",url="/Home/Experts" });
        var result = await matches.MatchAsync(CurrentUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("{queryId:int}")]
    public async Task<ActionResult<AiMatchResponse>> Get(int queryId, CancellationToken cancellationToken)
    {
        var result = await matches.GetQueryAsync(CurrentUserId(), queryId, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
