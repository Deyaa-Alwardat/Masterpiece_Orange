namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class AuditLog
{
    public int Id { get; set; }
    public int? ActorId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; }
}
