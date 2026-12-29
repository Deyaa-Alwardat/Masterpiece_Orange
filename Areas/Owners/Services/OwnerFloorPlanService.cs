using System.ComponentModel.DataAnnotations;
using System.Data;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public sealed class OwnerFloorPlanService(NexusDbContext db, IUserProfileService profiles)
{
    public async Task<OwnerFloorPlanPage?> LoadAsync(int owner, string stamp, int spaceId, CancellationToken ct)
    {
        var space = await db.Spaces.AsNoTracking().SingleOrDefaultAsync(s => s.Id == spaceId && s.OwnerId == owner && db.Users.Any(u => u.Id == owner && u.Role == "owner" && u.Status == "active" && u.SecurityStamp == stamp), ct);
        if (space is null || await WorkspaceRemovalRules.Requests(db).AnyAsync(a => a.SpaceId == spaceId && (a.Status == "pending" || a.Status == "approved"), ct)) return null;
        var image = await db.SpaceImages.Where(i => i.SpaceId == spaceId && i.Kind == "floor").OrderByDescending(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync(ct);
        var layout = await db.SpaceFloorPlans.AsNoTracking().SingleOrDefaultAsync(p => p.SpaceId == spaceId && p.ImageId == image, ct);
        var units = await db.Units.AsNoTracking().Where(u => u.SpaceId == spaceId).OrderBy(u => u.UnitType).ThenBy(u => u.Code).Take(200).ToListAsync(ct);
        return new OwnerFloorPlanPage
        {
            Profile = await profiles.GetProfileAsync(owner, ct), SpaceName = space.Name,
            Edit = new() { SpaceId = spaceId, Version = Convert.ToBase64String(space.RowVersion), ImageId = image ?? 0, Width = layout?.Width ?? 24, Depth = layout?.Depth ?? 16,
                Positions = units.Select(u => new OwnerFloorPosition { UnitId = u.Id, Version = Convert.ToBase64String(u.RowVersion), X = layout is null ? null : u.PlanX, Y = layout is null ? null : u.PlanY }).ToList() },
            Units = units.Select(u => new OwnerFloorUnit(u.Id,u.Code,u.Name??u.Code,u.UnitType,u.Zone,u.Capacity,u.IsBlocked)).ToList()
        };
    }

    public async Task SaveAsync(int owner, string stamp, OwnerFloorPlanEdit form, CancellationToken ct)
    {
        Validator.ValidateObject(form, new ValidationContext(form), true);
        foreach (var position in form.Positions) Validator.ValidateObject(position, new ValidationContext(position), true);
        if (form.Positions.Select(p => p.UnitId).Distinct().Count() != form.Positions.Count) throw new ValidationException("Place each desk or room exactly once.");
        if (decimal.Round(form.Width,2) != form.Width || decimal.Round(form.Depth,2) != form.Depth) throw new ValidationException("Floor dimensions use at most two decimal places.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={owner}", ct);
        if (!await db.Users.AnyAsync(u => u.Id == owner && u.Role == "owner" && u.Status == "active" && u.SecurityStamp == stamp, ct)) throw new UnauthorizedAccessException();
        var space = await db.Spaces.SingleOrDefaultAsync(s => s.Id == form.SpaceId && s.OwnerId == owner, ct) ?? throw new KeyNotFoundException();
        await WorkspaceRemovalRules.EnsureEditableAsync(db, space.Id, ct);
        if (!VersionMatches(form.Version, space.RowVersion)) throw new DbUpdateConcurrencyException();
        if (!await db.SpaceImages.AnyAsync(i => i.Id == form.ImageId && i.SpaceId == space.Id && i.Kind == "floor", ct)) throw new ValidationException("Upload the floor-plan image for this workspace first.");
        var units = await db.Units.Where(u => u.SpaceId == space.Id).OrderBy(u => u.Id).ToListAsync(ct);
        if (!units.Select(u => u.Id).ToHashSet().SetEquals(form.Positions.Select(p => p.UnitId))) throw new DbUpdateConcurrencyException("The workspace units changed.");
        foreach (var unit in units)
        {
            var position = form.Positions.Single(p => p.UnitId == unit.Id);
            if (!VersionMatches(position.Version, unit.RowVersion)) throw new DbUpdateConcurrencyException();
            var (halfX,halfY) = WorkspaceFloorPlans.HalfSize(unit.UnitType);
            var x = decimal.Round(position.X!.Value,6); var y = decimal.Round(position.Y!.Value,6);
            if (x*form.Width < halfX || (1-x)*form.Width < halfX || y*form.Depth < halfY || (1-y)*form.Depth < halfY)
                throw new ValidationException("Keep every unit fully inside the floor boundaries.");
            unit.PlanX = x; unit.PlanY = y;
        }
        for (var i=0;i<units.Count;i++) for (var j=i+1;j<units.Count;j++)
        {
            var a=units[i];var b=units[j];var sa=WorkspaceFloorPlans.HalfSize(a.UnitType);var sb=WorkspaceFloorPlans.HalfSize(b.UnitType);
            if (Math.Abs(a.PlanX!.Value-b.PlanX!.Value)*form.Width < sa.X+sb.X-0.01m && Math.Abs(a.PlanY!.Value-b.PlanY!.Value)*form.Depth < sa.Y+sb.Y-0.01m)
                throw new ValidationException("Desks and rooms overlap. Separate them before saving.");
        }
        var plan = await db.SpaceFloorPlans.SingleOrDefaultAsync(p => p.SpaceId == space.Id, ct);
        if (plan is null) { plan = new SpaceFloorPlan { SpaceId = space.Id }; db.SpaceFloorPlans.Add(plan); }
        plan.ImageId=form.ImageId;plan.Width=form.Width;plan.Depth=form.Depth;plan.UpdatedAt=DateTime.UtcNow;
        await WorkspaceDrafts.SaveAsync(db, space, ct);
        db.Entry(space).Property(s=>s.Name).IsModified=true;
        db.AuditLog.Add(new AuditLog { ActorId=owner,Action="owner_floor_plan_saved",Detail=$"Workspace {space.Id}; {units.Count} unit locations." });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    private static bool VersionMatches(string input, byte[] expected)
    { try { return Convert.FromBase64String(input).SequenceEqual(expected); } catch(FormatException) { return false; } }
}
