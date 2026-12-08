namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class ThreadParticipant
{
    public int ThreadId { get; set; }
    public int UserId { get; set; }
    public DateTime? LastReadAt { get; set; }
}
