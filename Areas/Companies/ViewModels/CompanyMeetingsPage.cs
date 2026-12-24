using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyMeetingsQuery
{
    public string Kind { get; set; } = "all";
    public string Group { get; set; } = "upcoming";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public void Normalize()
    {
        Kind = Kind is "team" or "expert" ? Kind : "all";
        Group = Group is "past" or "cancelled" or "all" ? Group : "upcoming";
        Q = (Q ?? "").Trim();
        if (Q.Length > 80) Q = Q[..80];
        Page = Math.Max(1, Page);
    }
}

public sealed class CompanyMeetingsPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public CompanyMeetingsQuery Filters { get; set; } = new();
    public List<CompanyMeetingCard> Items { get; set; } = [];
    public int Matches { get; set; }
    public int Pages => Math.Max(1, (Matches + 7) / 8);
    public CompanyMeetingCard? Selected { get; set; }
    public List<string> Attendees { get; set; } = [];
    public MeetingEdit Form { get; set; } = new();
    public string? CancelToken { get; set; }
    public string? InviteUrl { get; set; }
    public string? Error { get; set; }
    public int ActorId { get; set; }
}

public sealed class CompanyMeetingCard
{
    public int Id { get; set; }
    public string Kind { get; set; } = "team";
    public string Reference => (Kind == "team" ? "M-" : "S-") + Id;
    public string Title { get; set; } = "";
    public string? Agenda { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CreatedAt { get; set; }
    public TimeOnly Time { get; set; }
    public int Duration { get; set; }
    public string Status { get; set; } = "";
    public string Payment { get; set; } = "";
    public int BookerId { get; set; }
    public int AttendeeCount { get; set; }
    public bool HasRoom { get; set; }
    public DateTime StartUtc => BookingTime.StartUtc(Date, Time);
    public DateTime EndUtc => StartUtc.AddMinutes(Duration);
    public bool Active => Kind == "team" ? Status == "scheduled" : Status == "confirmed" && Payment == "paid";
    public bool CanJoin(int actorId) => Active && HasRoom && (Kind == "team" || BookerId == actorId) && DateTime.UtcNow >= StartUtc.AddMinutes(-15) && DateTime.UtcNow < EndUtc;
    public bool CanCalendar(int actorId) => Active && EndUtc > DateTime.UtcNow && (Kind == "team" || BookerId == actorId);
    public string StatusLabel => Status is "cancelled" or "declined" ? CompanyDashboardPage.StatusLabel(Status) : EndUtc <= DateTime.UtcNow || Status is "done" or "completed" ? "Finished" : Kind == "expert" ? CompanyDashboardPage.StatusLabel(Status) : "Scheduled";
}

public sealed class MeetingEdit : IValidatableObject
{
    [Required, StringLength(90, MinimumLength = 3)]
    public string Title { get; set; } = "";
    public DateOnly Date { get; set; }
    public TimeOnly Time { get; set; }
    public int Duration { get; set; } = 45;
    [StringLength(300)]
    public string? Agenda { get; set; }
    [StringLength(3200)]
    public string? Attendees { get; set; }
    [Required, StringLength(4096)]
    public string Token { get; set; } = "";
    public string[] Emails() => (Attendees ?? "").Split([',', ';', ' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(x => x.ToLowerInvariant()).Distinct().ToArray();
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (string.IsNullOrWhiteSpace(Title) || Title.Trim().Length < 3 || Title.Any(char.IsControl)) yield return new("Enter a title of 3 to 90 characters without control characters.", [nameof(Title)]);
        if (!new[] {
 15, 30, 45, 60, 90, 120 }
.Contains(Duration)) yield return new("Choose an available meeting duration.", [nameof(Duration)]);
        if (Agenda?.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')) == true) yield return new("Enter a valid agenda.", [nameof(Agenda)]);
        if (Time.Second != 0 || Time.Ticks % TimeSpan.TicksPerMinute != 0) yield return new("Choose a start time in whole minutes.", [nameof(Time)]);
        var emails = Emails();
        if (emails.Length > 20 || emails.Any(x => x.Length > 150 || !MailAddress.TryCreate(x, out var address) || address.Address != x)) yield return new("Enter up to 20 valid email addresses.", [nameof(Attendees)]);
    }
}

public sealed class ConfirmMeetingCancel
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }
    [Required, StringLength(4096)]
    public string Token { get; set; } = "";
}
