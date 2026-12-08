using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.Services;

// These read-only details are also included in the existing approval snapshot hash.
public static class AdminApplicationDetails
{
    private static Task<ApprovalContact> ContactAsync(NexusDbContext db, int userId, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new ApprovalContact(u.Phone, u.City, u.Bio, u.AvatarImage != null)).SingleAsync(ct);

    public static async Task<ApprovalWorkspaceDetails> WorkspaceAsync(NexusDbContext db, Space space, int approvalId, CancellationToken ct)
    {
        var page = new ApprovalWorkspaceDetails { Listing = space, Contact = await ContactAsync(db, space.OwnerId, ct) };
        page.Units = await db.Units.AsNoTracking().Where(u => u.SpaceId == space.Id).OrderBy(u => u.UnitType).ThenBy(u => u.Code).ToListAsync(ct);
        page.Amenities = await (from link in db.SpaceAmenities.AsNoTracking() join amenity in db.Amenities on link.AmenityId equals amenity.Id where link.SpaceId == space.Id orderby amenity.Label select amenity.Label).ToListAsync(ct);
        page.Extras = await (from link in db.SpaceServices.AsNoTracking() join service in db.Services on link.ServiceId equals service.Id where link.SpaceId == space.Id orderby service.Name select new ApprovalExtra(service.Name, link.Price)).ToListAsync(ct);
        var photos = await db.SpaceImages.AsNoTracking().Where(i => i.SpaceId == space.Id).OrderByDescending(i => i.IsCover).ThenBy(i => i.Id).Select(i => new { i.Id, i.Kind, i.Content, i.IsCover }).ToListAsync(ct);
        page.Images = photos.Select(i => new ApprovalImage(i.Id, i.Kind, Convert.ToHexString(SHA256.HashData(i.Content)), i.IsCover)).ToList();
        page.Floor = await db.SpaceFloorPlans.AsNoTracking().SingleOrDefaultAsync(p => p.SpaceId == space.Id, ct);
        object? layout = null;
        var floorImage = page.Images.FirstOrDefault(i => i.Kind == "floor");
        if (floorImage is not null)
        {
            Dictionary<string, decimal[]> Positions(bool desks) => page.Units.Where(u => (u.UnitType == "desk") == desks && u.PlanX.HasValue && u.PlanY.HasValue)
                .ToDictionary(u => u.Id.ToString(), u => new[] { u.PlanX!.Value, u.PlanY!.Value });
            layout = new { w = page.Floor?.Width ?? 24, d = page.Floor?.Depth ?? 16,
                plan = $"/Admin/Approvals/WorkspaceImage/{approvalId}?image={floorImage.Id}", desks = Positions(true), rooms = Positions(false) };
        }
        page.Visual = new {
            desks = page.Units.Where(u => u.UnitType == "desk").Select(u => new { id = u.Id.ToString(), label = u.Code, zone = u.Zone ?? "quiet", blocked = u.IsBlocked, busy = false }),
            rooms = page.Units.Where(u => u.UnitType != "desk").Select(u => new { id = u.Id.ToString(), name = u.Code, type = u.UnitType, capacity = u.Capacity, blocked = u.IsBlocked, busy = false }), layout };
        return page;
    }

    public static async Task<ApprovalExpertDetails> ExpertAsync(NexusDbContext db, Expert expert, CancellationToken ct)
    {
        var page = new ApprovalExpertDetails { Profile = expert, Contact = await ContactAsync(db, expert.UserId, ct) };
        page.Skills = await (from link in db.ExpertSkills.AsNoTracking() join skill in db.Skills on link.SkillId equals skill.Id where link.ExpertId == expert.Id orderby skill.Name select skill.Name).ToListAsync(ct);
        page.Availability = await (from period in db.ExpertAvailability.AsNoTracking() join space in db.Spaces on period.SpaceId equals space.Id into places from space in places.DefaultIfEmpty()
            where period.ExpertId == expert.Id orderby period.Weekday, period.StartTime, period.Id
            select new ApprovalPeriod(period.Weekday, period.StartTime, period.EndTime, period.Mode, period.SpaceId, space == null ? null : space.Name + " · " + space.City)).ToListAsync(ct);
        page.HomeSpace = await db.Spaces.AsNoTracking().Where(s => s.Id == expert.HomeSpaceId).Select(s => s.Name + " · " + s.City + " · " + s.Address).SingleOrDefaultAsync(ct);
        return page;
    }
}
