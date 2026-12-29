using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class DayPlanCriteria : IValidatableObject
{
    [DisplayFormat(ConvertEmptyStringToNull = false), StringLength(1200)] public string Prompt { get; set; } = "";
    [Range(1, int.MaxValue)] public int? AnalysisId { get; set; }
    public DateOnly Date { get; set; } = WorkspaceFilters.DefaultDate;
    [Range(1, 100)] public int People { get; set; } = 1;
    [StringLength(40)] public string? City { get; set; }
    [Range(typeof(decimal), "1", "100000")] public decimal? MaxBudget { get; set; }
    [RegularExpression("^(any|quiet|social)$")] public string Zone { get; set; } = "any";
    [RegularExpression("^(any|desk|private|team)$")] public string UnitType { get; set; } = "any";
    [RegularExpression("^(daily|hourly)$")] public string DurationType { get; set; } = "daily";
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public bool RoomOnly { get; set; }
    public bool Adjacent { get; set; }
    public bool NeedExpert { get; set; }
    [StringLength(120)] public string? ExpertTopic { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (City is not null && City.Length > 0 && !JordanGovernorates.All.Any(c => c.Name == City))
            yield return new("Choose a governorate from the list.", [nameof(City)]);
        if (DurationType == "hourly" && (!StartTime.HasValue || !EndTime.HasValue || StartTime >= EndTime))
            yield return new("Choose a start and end time within the same day.", [nameof(StartTime), nameof(EndTime)]);
        if (NeedExpert && string.IsNullOrWhiteSpace(ExpertTopic))
            yield return new("Describe the expertise you need.", [nameof(ExpertTopic)]);
        if (MaxBudget.HasValue && decimal.Round(MaxBudget.Value, 2) != MaxBudget.Value)
            yield return new("Use a budget with at most two decimal places.", [nameof(MaxBudget)]);
        if (DurationType == "hourly" && new[] { StartTime, EndTime }.Any(t => t.HasValue && (t.Value.Minute % 30 != 0 || t.Value.Second != 0)))
            yield return new("Choose times in 30-minute steps.", [nameof(StartTime), nameof(EndTime)]);
    }
    internal DayPlanCriteria Copy() => (DayPlanCriteria)MemberwiseClone();
    public WorkspaceSchedule Schedule() => new() { Date = Date, DurationType = DurationType, StartTime = StartTime, EndTime = EndTime };
}

public sealed class DayPlannerPage : MemberBookingsPage
{
    public DayPlannerPage() { Title = "Plan my day"; Subtitle = "Your workspace, your team and the right expertise — one clear plan."; }
    public DayPlanCriteria Form { get; set; } = new();
    public bool AiReady { get; set; }
    public string ModelName { get; set; } = "";
    public int Window { get; set; } = 30;
    public bool Understood { get; set; }
    public bool Searched { get; set; }
    public int? PlanId { get; set; }
    public int? SelectedSpaceId { get; set; }
    public DayPlanBookedDetails? BookedDetails { get; set; }
    public string? Error { get; set; }
    public string? Notice { get; set; }
    public decimal? LowestTotal { get; set; }
    public List<DayPlanOption> Options { get; set; } = [];
    public List<DayPlanHistory> History { get; set; } = [];
}

public sealed class DayPlanOption
{
    public string? CoverUrl { get; set; }
    public int SpaceId { get; set; }
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public bool Instant { get; set; }
    public List<int> UnitIds { get; set; } = [];
    public List<string> Units { get; set; } = [];
    public string UnitType { get; set; } = "desk";
    public int Capacity { get; set; }
    public bool MappedCluster { get; set; }
    public WorkspacePrice Price { get; set; } = new(0, 0, 0, 0, 0);
    public DayPlanExpert? Expert { get; set; }
    public decimal Total => Price.Total + (Expert?.Total ?? 0);
    public List<string> Reasons { get; set; } = [];
    public object? Visual { get; set; }
}
public sealed record DayPlanExpert(int Id, string Name, string Title, DateOnly Date, TimeOnly Time, decimal Base, decimal Fee)
{
    public decimal Total => Base + Fee;
}
public sealed record DayPlanHistory(int Id, string Prompt, DateTime CreatedAt);

public sealed record DayPlanBookingRecord(int SpaceId, int BookingId, int? SessionId);
public sealed record DayPlanBookedDetails(int SpaceId, int BookingId, string SpaceName, string BookingStatus, string BookingPayment, decimal BookingTotal, int? SessionId, string? SessionStatus, string? SessionPayment, decimal? SessionTotal);
