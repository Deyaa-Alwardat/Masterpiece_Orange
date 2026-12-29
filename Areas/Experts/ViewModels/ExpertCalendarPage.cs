using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed class ExpertCalendarPage
{
    public UserProfileResponse? Profile { get; set; }
    public string Status { get; set; } = "missing";
    public string? LoadError { get; set; }
    public DateOnly Selected { get; set; }
    public DateOnly Today { get; set; }
    public DateOnly Month => new(Selected.Year, Selected.Month, 1);
    public bool HasPrevious { get; set; }
    public bool HasNext { get; set; }
    public int Upcoming { get; set; }
    public int Pending { get; set; }
    public List<ExpertSessionCard> Sessions { get; set; } = [];
    public List<CalendarSpace> Spaces { get; set; } = [];
    public ExpertCalendarEdit Edit { get; set; } = new();
    public List<CalendarPeriod> DatePeriods { get; set; } = [];
    public static string[] Days { get; } = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
}
public sealed record CalendarSpace(int Id, string Name, string City);
public sealed class ExpertCalendarEdit : IValidatableObject
{
    [Required, StringLength(4096)] public string EditToken { get; set; } = "";
    [MaxLength(101)] public List<CalendarPeriod> Periods { get; set; } = [];
    public bool AllowEmptySchedule { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var active = Periods.Where(p => p.Enabled).ToList();
        if (active.Count == 0 && !AllowEmptySchedule) yield return new("Add a period or confirm that you want to pause new bookings.");
        if (active.Count > 50) yield return new("You can save up to 50 weekly periods.");
        foreach (var period in active)
        {
            if (period.StartTime.Minute % 30 != 0 || period.EndTime.Minute % 30 != 0 || period.StartTime.Ticks % TimeSpan.TicksPerMinute != 0 || period.EndTime.Ticks % TimeSpan.TicksPerMinute != 0 ||
                period.EndTime.Ticks - period.StartTime.Ticks < TimeSpan.TicksPerHour || period.EndTime > new TimeOnly(23, 0))
                yield return new("Use half-hour boundaries, at least one full hour, ending by 23:00.");
            if (period.Mode == "online" && period.SpaceId != null || period.Mode == "space" && period.SpaceId == null)
                yield return new("Choose a workspace for in-person periods, and no workspace for online periods.");
        }
        foreach (var day in active.GroupBy(p => p.Weekday))
        {
            var ordered = day.OrderBy(p => p.StartTime).ToArray();
            if (ordered.Zip(ordered.Skip(1), (first, next) => first.EndTime > next.StartTime).Any(x => x))
                yield return new("Weekly periods cannot overlap, even across different session types or workspaces.");
        }
    }
}
public sealed class CalendarPeriod
{
    public bool Enabled { get; set; }
    public DateOnly? SpecificDate { get; set; }
    public int Id { get; set; }
    [Range(0, 6)] public int Weekday { get; set; }
    public TimeOnly StartTime { get; set; } = new(9, 0);
    public TimeOnly EndTime { get; set; } = new(17, 0);
    [Required, RegularExpression("^(online|space)$")] public string Mode { get; set; } = "online";
    [Range(1, int.MaxValue)] public int? SpaceId { get; set; }
}
