namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public class ExpertAvailability
{
    public int Id { get; set; }
    public int ExpertId { get; set; }
    public int? SpaceId { get; set; }
    public byte Weekday { get; set; }
    public DateOnly? SpecificDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Mode { get; set; } = "space";
}
