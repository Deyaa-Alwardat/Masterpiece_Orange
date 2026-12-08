using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Interfaces;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Infrastructure.Repositories;

public class SpaceRepository(NexusDbContext dbContext) : ISpaceRepository
{
    public async Task<IReadOnlyList<Space>> GetActiveAsync(string? search, CancellationToken cancellationToken = default)
    {
        // Only show approved spaces and keep the query on the database.
        var query = dbContext.Spaces.AsNoTracking().Where(space => space.Status == "active");
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(space => space.Name.Contains(term) || space.Area.Contains(term) || space.City.Contains(term));
        }

        return await query.OrderBy(space => space.Name).ToListAsync(cancellationToken);
    }

    public Task<Space?> GetActiveByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.Spaces.AsNoTracking()
            .SingleOrDefaultAsync(space => space.Id == id && space.Status == "active", cancellationToken);
}
