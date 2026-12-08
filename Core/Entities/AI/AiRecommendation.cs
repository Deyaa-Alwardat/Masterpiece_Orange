namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public class AiRecommendation
{
    public int Id { get; set; }
    public int QueryId { get; set; }
    public int? SpaceId { get; set; }
    public int? ExpertId { get; set; }
    public int Rank { get; set; }
    public decimal Score { get; set; }
    public string Reason { get; set; } = string.Empty;
}
