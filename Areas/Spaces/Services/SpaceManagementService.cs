using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Shared;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.Services;

public class SpaceManagementService(NexusDbContext dbContext) : ISpaceManagementService
{
    public async Task<IReadOnlyList<SpaceResponse>> GetMineAsync(int ownerId, CancellationToken cancellationToken)
    {
        // Owners only see their own listings, including pending listings awaiting review.
        var spaces = await dbContext.Spaces.AsNoTracking()
            .Where(space => space.OwnerId == ownerId)
            .OrderByDescending(space => space.CreatedAt)
            .ToListAsync(cancellationToken);
        var archived = await WorkspaceRemovalRules.Requests(dbContext).Where(a => a.Status == "approved" && a.SubmittedBy == ownerId).Select(a => a.SpaceId).ToListAsync(cancellationToken);
        return spaces.Select(s => archived.Contains(s.Id) ? ToResponse(s) with { Status = "archived" } : ToResponse(s)).ToArray();
    }

    public async Task<SpaceResponse> CreateAsync(int ownerId, SaveSpaceRequest request, CancellationToken cancellationToken)
    {
        // Every new listing starts pending so it cannot appear publicly before admin review.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var space = new Space
        {
            OwnerId = ownerId,
            Status = "pending"
        };
        ApplyChanges(space, request);
        dbContext.Spaces.Add(space);
        await dbContext.SaveChangesAsync(cancellationToken);
        dbContext.ApprovalRequests.Add(new ApprovalRequest
        {
            SubmittedBy = ownerId,
            SpaceId = space.Id,
            Kind = "space",
            Status = "pending"
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(space);
    }

    public async Task<SpaceResponse?> UpdateAsync(int ownerId, int spaceId, SaveSpaceRequest request, CancellationToken cancellationToken)
    {
        // Match both ids and serialize against removal approval.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM dbo.users WITH (UPDLOCK,HOLDLOCK) WHERE id={ownerId}", cancellationToken);
        var space = await dbContext.Spaces.SingleOrDefaultAsync(
            item => item.Id == spaceId && item.OwnerId == ownerId, cancellationToken);
        if (space is null) return null;
        if (await WorkspaceRemovalRules.Requests(dbContext).AnyAsync(a => a.SpaceId == space.Id && (a.Status == "pending" || a.Status == "approved"), cancellationToken)) return null;

        ApplyChanges(space, request);
        if (space.Status is "active" or "rejected")
        {
            space.Status = "pending";
            dbContext.ApprovalRequests.Add(new ApprovalRequest
            {
                SubmittedBy = ownerId,
                SpaceId = space.Id,
                Kind = "space",
                Status = "pending"
            });
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(space);
    }

    private static void ApplyChanges(Space space, SaveSpaceRequest request)
    {
        space.Name = request.Name.Trim();
        space.Area = request.Area.Trim();
        space.City = request.City.Trim();
        space.DailyPrice = request.DailyPrice;
        space.HourlyPrice = request.HourlyPrice;
        space.Address = Clean(request.Address);
        space.OpeningHours = NEXUS_Masterpiece_Orange.Areas.Payments.Services.WorkspaceHours.Read(request.OpeningHours).Canonical;
        space.Description = Clean(request.Description);
        space.InstantApproval = request.InstantApproval;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static SpaceResponse ToResponse(Space item) => new(
        item.Id, item.Name, item.Area, item.City, item.DailyPrice,
        item.HourlyPrice, item.RatingAvg, item.Status, item.Description);
}
