namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class SupportTicket
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "open";
    public string? Reply { get; set; }
    public DateTime CreatedAt { get; set; }
}
