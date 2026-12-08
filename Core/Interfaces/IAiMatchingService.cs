using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

namespace NEXUS_Masterpiece_Orange.Core.Interfaces;

public interface IAiMatchingService
{
    Task<AiMatchResponse> MatchAsync(int userId, AiMatchRequest request, CancellationToken cancellationToken);
    Task<AiMatchResponse?> GetQueryAsync(int userId, int queryId, CancellationToken cancellationToken);
}
