using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.Services;

public static class WorkspaceDrafts
{
    public static async Task SaveAsync(NexusDbContext db, Space space, CancellationToken ct)
    {
        await WorkspaceRemovalRules.EnsureEditableAsync(db, space.Id, ct);
        space.Status = "draft";
        // Keep the old application for history, but prevent reviewing an edited version.
        foreach (var request in await db.ApprovalRequests.Where(a => a.SpaceId == space.Id && a.Kind == "space" && a.Status == "pending").ToListAsync(ct))
        {
            request.Status = "withdrawn";
            request.DecidedAt = DateTime.UtcNow;
            request.Note = "Owner returned the listing to draft before resubmitting.";
        }
    }
}
