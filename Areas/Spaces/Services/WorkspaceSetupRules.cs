using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public static class WorkspaceSetupRules
{
    public const string AddressIssue = "Add the workspace address.";
    public const string DescriptionIssue = "Add a short workspace description.";
    public const string PinIssue = "Choose a valid workspace map pin.";
    public const string UnitsIssue = "Add at least one bookable desk or room.";
    public const string CoverIssue = "Choose a cover image for this workspace.";
    public const string FloorIssue = "Place all units on the uploaded floor plan, or remove the optional plan to use the automatic layout.";

    public static int StepForIssue(string issue) => issue switch
    {
        AddressIssue or DescriptionIssue or PinIssue => 1,
        UnitsIssue => 2,
        _ => 3
    };

    public static async Task<List<string>> IssuesAsync(NexusDbContext db, Space space, CancellationToken ct)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(space.Address)) issues.Add(AddressIssue);
        if (string.IsNullOrWhiteSpace(space.Description)) issues.Add(DescriptionIssue);
        if ((space.Status is "draft" or "rejected") && WorkspaceLocation.SavedPin(space) is null) issues.Add(PinIssue);
        if (!await db.Units.AnyAsync(u => u.SpaceId == space.Id && !u.IsBlocked, ct)) issues.Add(UnitsIssue);
        if (!await db.SpaceImages.AnyAsync(i => i.SpaceId == space.Id && i.Kind == "photo" && i.IsCover, ct)) issues.Add(CoverIssue);
        var floor = await db.SpaceImages.Where(i => i.SpaceId == space.Id && i.Kind == "floor").Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
        if (floor.HasValue && (!await db.SpaceFloorPlans.AnyAsync(p => p.SpaceId == space.Id && p.ImageId == floor.Value, ct) || await db.Units.AnyAsync(u => u.SpaceId == space.Id && (u.PlanX == null || u.PlanY == null), ct)))
            issues.Add(FloorIssue);
        return issues;
    }

}
