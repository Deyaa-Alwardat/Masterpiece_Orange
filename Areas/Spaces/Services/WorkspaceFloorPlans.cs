using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public sealed class WorkspaceFloorLayout
{
    public decimal W { get; set; } = 24;
    public decimal D { get; set; } = 16;
    public string Plan { get; set; } = "";
    public bool Configured { get; set; }
    public Dictionary<string, decimal[]> Desks { get; set; } = [];
    public Dictionary<string, decimal[]> Rooms { get; set; } = [];
    public List<string> Unplaced { get; set; } = [];
}

public static class WorkspaceFloorPlans
{
    // Footprints include the space occupied by furniture and chairs in the existing 3D model.
    public static (decimal X, decimal Y) HalfSize(string type) => type switch
    { "private" => (1.85m, 1.85m), "team" => (2.45m, 2.15m), _ => (1.05m, 1.5m) };

    public static async Task<WorkspaceFloorLayout?> ReadAsync(NexusDbContext db, int spaceId, IReadOnlyList<WorkspaceUnit> units, bool ownerImage, CancellationToken ct)
    {
        var image = await db.SpaceImages.AsNoTracking().Where(i => i.SpaceId == spaceId && i.Kind == "floor").OrderByDescending(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
        if (image is null) return null;
        var saved = await db.SpaceFloorPlans.AsNoTracking().SingleOrDefaultAsync(p => p.SpaceId == spaceId && p.ImageId == image, ct);
        var result = new WorkspaceFloorLayout { W = saved?.Width ?? 24, D = saved?.Depth ?? 16, Configured = saved is not null, Plan = (ownerImage ? "/Owners/Inventory/Image/" : "/Spaces/Spaces/Photo/") + image };
        var labels = WorkspaceUnitLabels.Create(units);
        var ids = units.Select(u => u.Id).ToArray();
        var positions = await db.Units.AsNoTracking().Where(u => u.SpaceId == spaceId && ids.Contains(u.Id)).ToListAsync(ct);
        foreach (var unit in positions)
        {
            var label = labels[unit.Id];
            if (saved is null || !unit.PlanX.HasValue || !unit.PlanY.HasValue) { result.Unplaced.Add(label); continue; }
            (unit.UnitType == "desk" ? result.Desks : result.Rooms)[label] = [unit.PlanX.Value, unit.PlanY.Value];
        }
        return result;
    }
}
