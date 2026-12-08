namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class Meeting
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int CreatedBy { get; set; }
    public string Title { get; set; } = string.Empty;
    public DateOnly MeetingDate { get; set; }
    public TimeOnly MeetingTime { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public string? Agenda { get; set; }
    public string? RoomCode { get; set; }
    public string Status { get; set; } = "scheduled";
    public DateTime CreatedAt { get; set; }
}
