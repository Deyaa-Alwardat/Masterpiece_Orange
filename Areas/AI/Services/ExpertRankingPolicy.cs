using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public sealed record ExpertReviewFacts(decimal? Rating, int ReviewCount, int ReviewerCount, int CompletedSessions)
{
    public static ExpertReviewFacts Empty { get; } = new(null, 0, 0, 0);
    // A single 5-star review should not outweigh many consistent reviews.
    // Unrated profiles start neutral, rather than receiving a zero rating.
    public decimal ReliableRating => (3.5m * 5 + (Rating ?? 3.5m) * ReviewerCount) / (5 + ReviewerCount);
}

public sealed record ExpertAssessment(int ExpertId, string Fit, string Reason, IReadOnlyList<string> Evidence);

public static class ExpertRankingPolicy
{
    public const string Version = "specialty-evidence-v2";
    public static int FitOrder(string fit) => fit == "direct" ? 2 : fit == "related" ? 1 : 0;

    public static IReadOnlyList<ExpertAssessment> Rank(IEnumerable<ExpertAssessment> assessments,
        IReadOnlyDictionary<int, ExpertResponse> profiles, IReadOnlyDictionary<int, ExpertReviewFacts> facts)
    {
        // Separate sort keys: reviews can never promote a related profile above a direct specialist.
        return assessments.Where(a => FitOrder(a.Fit) > 0 && profiles.ContainsKey(a.ExpertId))
            .OrderByDescending(a => FitOrder(a.Fit))
            .ThenByDescending(a => facts.GetValueOrDefault(a.ExpertId, ExpertReviewFacts.Empty).ReliableRating)
            .ThenByDescending(a => facts.GetValueOrDefault(a.ExpertId, ExpertReviewFacts.Empty).CompletedSessions)
            .ThenBy(a => profiles[a.ExpertId].HourlyRate)
            .ThenBy(a => a.ExpertId) // Equal evidence has a stable order across refreshes.
            .Take(3).ToArray();
    }
}
