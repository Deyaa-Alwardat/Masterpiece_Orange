using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/support/tickets")]
public class SupportTicketsApiController(NexusDbContext db) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<SupportTicketResponse>>> Mine(CancellationToken ct)
    {
        var userId = CurrentUserId();
        return Ok(await db.SupportTickets.AsNoTracking().Where(item => item.UserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new SupportTicketResponse(item.Id, item.Category, item.Subject, item.Message, item.Status, item.Reply, item.CreatedAt))
            .ToListAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("member-support"), RequestSizeLimit(16 * 1024)]
    public async Task<ActionResult<SupportTicketResponse>> Create(CreateSupportTicketRequest request, CancellationToken ct)
    {
        var item = new SupportTicket
        {
            UserId = CurrentUserId(),
            Category = request.Category.Trim(),
            Subject = request.Subject.Trim(),
            Message = request.Message.Trim(),
            Status = "open",
            CreatedAt = DateTime.UtcNow
        };
        db.SupportTickets.Add(item);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created,
            new SupportTicketResponse(item.Id, item.Category, item.Subject, item.Message, item.Status, item.Reply, item.CreatedAt));
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
