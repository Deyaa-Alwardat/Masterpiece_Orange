using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

public class CreateMeetingRequest
{
    [Required, StringLength(90, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }

    [Range(15, 240)]
    public int DurationMinutes { get; set; } = 30;

    [MaxLength(20)]
    public List<string> Attendees { get; set; } = [];

    [StringLength(300)]
    public string? Agenda { get; set; }
}

public record CompanyMeetingResponse(string Id, string Kind, string Title, DateOnly Date, TimeOnly Time,
    int DurationMinutes, IReadOnlyList<string> Attendees, string? Agenda, string Status, int? ReferenceId,
    string Room, string Url);
