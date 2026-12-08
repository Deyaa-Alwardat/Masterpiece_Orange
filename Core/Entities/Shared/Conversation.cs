namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class Conversation
{
    public int Id { get; set; }
    public int? SpaceId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
