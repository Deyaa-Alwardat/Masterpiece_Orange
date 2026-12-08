using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

namespace NEXUS_Masterpiece_Orange.Core.Interfaces;

public interface ISpaceManagementService
{
    Task<IReadOnlyList<SpaceResponse>> GetMineAsync(int ownerId, CancellationToken cancellationToken);
    Task<SpaceResponse> CreateAsync(int ownerId, SaveSpaceRequest request, CancellationToken cancellationToken);
    Task<SpaceResponse?> UpdateAsync(int ownerId, int spaceId, SaveSpaceRequest request, CancellationToken cancellationToken);
}
