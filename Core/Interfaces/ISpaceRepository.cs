using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Core.Interfaces;

public interface ISpaceRepository
{
    Task<IReadOnlyList<Space>> GetActiveAsync(string? search, CancellationToken cancellationToken = default);
    Task<Space?> GetActiveByIdAsync(int id, CancellationToken cancellationToken = default);
}
