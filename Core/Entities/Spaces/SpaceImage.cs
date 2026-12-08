namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public sealed class SpaceImage
{
    public int Id { get; set; }
    public int SpaceId { get; set; }
    public string Kind { get; set; } = "photo";
    public bool IsCover { get; set; }
    public byte[] Content { get; set; } = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
