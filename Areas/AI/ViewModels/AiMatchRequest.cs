using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

public class AiMatchRequest
{
    [Required, RegularExpression("^(space|expert)$")]
    public string Kind { get; set; } = "space";

    [StringLength(2000)]
    public string? Prompt { get; set; }

    [StringLength(60)]
    public string? City { get; set; }

    [StringLength(80)]
    public string? Area { get; set; }

    [Range(0, 100000)]
    public decimal? MaxPrice { get; set; }
}

public record AiMatchRecommendationResponse(
    int TargetId,
    string Name,
    string Description,
    decimal Price,
    decimal Score,
    string Reason);

public record AiMatchResponse(int QueryId, string Kind, DateTime CreatedAt, IReadOnlyList<AiMatchRecommendationResponse> Recommendations);
