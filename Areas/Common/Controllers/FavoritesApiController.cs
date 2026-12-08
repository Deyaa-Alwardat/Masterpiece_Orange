using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Areas.Common.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/favorites")]
public class FavoritesApiController(NexusDbContext db) : ControllerBase
{
    [HttpGet("spaces")]
    public async Task<IActionResult> GetSpaces(CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var userId = CurrentUserId();
        var items = await (from favorite in db.FavoriteSpaces.AsNoTracking()
                           join space in db.Spaces.AsNoTracking() on favorite.SpaceId equals space.Id
                           where favorite.UserId == userId && space.Status == "active"
                           orderby favorite.SavedAt descending
                           select new { space.Id, space.Name, space.City, space.Area, space.DailyPrice, space.HourlyPrice, favorite.SavedAt })
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("spaces/{spaceId:int}")]
    public async Task<IActionResult> AddSpace(int spaceId, CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var userId = CurrentUserId();
        if (!await db.Spaces.AnyAsync(item => item.Id == spaceId && item.Status == "active", ct)) return NotFound();
        var favorite = await db.FavoriteSpaces.FindAsync([userId, spaceId], ct);
        if (favorite is null)
        {
            db.FavoriteSpaces.Add(new FavoriteSpace { UserId = userId, SpaceId = spaceId, SavedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpDelete("spaces/{spaceId:int}")]
    public async Task<IActionResult> RemoveSpace(int spaceId, CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var item = await db.FavoriteSpaces.FindAsync([CurrentUserId(), spaceId], ct);
        if (item is null) return NotFound();
        db.FavoriteSpaces.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("experts")]
    public async Task<IActionResult> GetExperts(CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var userId = CurrentUserId();
        var items = await (from favorite in db.FavoriteExperts.AsNoTracking()
                           join expert in db.Experts.AsNoTracking() on favorite.ExpertId equals expert.Id
                           where favorite.UserId == userId && expert.Status == "approved"
                           orderby favorite.SavedAt descending
                           select new { expert.Id, expert.Title, expert.Bio, expert.HourlyRate, expert.RatingAvg, favorite.SavedAt })
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("experts/{expertId:int}")]
    public async Task<IActionResult> AddExpert(int expertId, CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var userId = CurrentUserId();
        if (!await db.Experts.AnyAsync(item => item.Id == expertId && item.Status == "approved", ct)) return NotFound();
        var favorite = await db.FavoriteExperts.FindAsync([userId, expertId], ct);
        if (favorite is null)
        {
            db.FavoriteExperts.Add(new FavoriteExpert { UserId = userId, ExpertId = expertId, SavedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpDelete("experts/{expertId:int}")]
    public async Task<IActionResult> RemoveExpert(int expertId, CancellationToken ct)
    {
        if (User.IsInRole("company")) return Conflict(new { error = "Use /Companies/Saved to manage your private shortlist." });
        var item = await db.FavoriteExperts.FindAsync([CurrentUserId(), expertId], ct);
        if (item is null) return NotFound();
        db.FavoriteExperts.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
