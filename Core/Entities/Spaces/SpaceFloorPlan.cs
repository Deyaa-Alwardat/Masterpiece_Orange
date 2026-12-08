namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public sealed class SpaceFloorPlan
{
    public int SpaceId { get; set; }
    public int ImageId { get; set; }
    public decimal Width { get; set; } = 24;
    public decimal Depth { get; set; } = 16;
    public byte[] RowVersion { get; set; } = [];
    public DateTime UpdatedAt { get; set; }
}
