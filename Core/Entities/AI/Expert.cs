namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public class Expert
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? HomeSpaceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal? RatingAvg { get; set; }
    public int SessionsCount { get; set; } = 0;
    public string Status { get; set; } = "pending";
}
