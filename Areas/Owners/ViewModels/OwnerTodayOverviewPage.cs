namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerTodayOverviewPage
{
    public bool Arabic { get; set; }
    public DateTime AsOfAmman { get; init; }
    public int DecisionCount { get; set; }
    public int VisitCount { get; set; }
    public int ServiceCount { get; set; }
    public List<OwnerTodayBooking> Decisions { get; set; } = [];
    public List<OwnerTodayBooking> Visits { get; set; } = [];
    public List<OwnerTodayService> Services { get; set; } = [];
    public const int Limit = 5;
}
public sealed record OwnerTodayBooking(int Id, string Guest, string Space, DateOnly Date,
    TimeOnly? Start, TimeOnly? End, string Duration, DateTime? ReviewBy);
public sealed record OwnerTodayService(int Id, int BookingId, string Space, string Service, string Unit, string Status);
