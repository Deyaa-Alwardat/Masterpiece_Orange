namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class Message
{
    public int Id { get; set; }
    public Guid? ClientRequestId { get; set; }
    public int ThreadId { get; set; }
    public int SenderId { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime SentAt { get; set; }
}
