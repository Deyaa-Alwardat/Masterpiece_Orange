using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public static class WorkspaceSetupRules
{
    public static async Task<List<string>> IssuesAsync(NexusDbContext db, Space space, CancellationToken ct)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(space.Address)) issues.Add("Add the workspace address.");
        if (string.IsNullOrWhiteSpace(space.Description)) issues.Add("Add a short workspace description.");
        if (!await db.Units.AnyAsync(u => u.SpaceId == space.Id && !u.IsBlocked, ct)) issues.Add("Add at least one bookable desk or room.");
        if (!await db.SpaceImages.AnyAsync(i => i.SpaceId == space.Id && i.Kind == "photo" && i.IsCover, ct)) issues.Add("Choose a cover image for this workspace.");
        var floor = await db.SpaceImages.Where(i => i.SpaceId == space.Id && i.Kind == "floor").Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
        if (floor.HasValue && (!await db.SpaceFloorPlans.AnyAsync(p => p.SpaceId == space.Id && p.ImageId == floor.Value, ct) || await db.Units.AnyAsync(u => u.SpaceId == space.Id && (u.PlanX == null || u.PlanY == null), ct)))
            issues.Add("Place all units on the uploaded floor plan, or remove the optional plan to use the automatic layout.");
        return issues;
    }

}
