namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public class AiQuery
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public string? InputJson { get; set; }
    public string? Provider { get; set; }
    public string? Model { get; set; }
    public string Status { get; set; } = "queued";
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
