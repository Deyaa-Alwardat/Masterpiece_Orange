using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerDashboardPage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public int ActiveSpaces { get; set; }
    public int PendingSpaces { get; set; }
    public int TotalSpaces { get; set; }
    public int PendingRequests { get; set; }
    public int TodayCount { get; set; }
    public int OpenServices { get; set; }
    public int BookableUnits { get; set; }
    public int OccupiedUnits { get; set; }
    public decimal Available { get; set; }
    public decimal EarnedThisMonth { get; set; }
    public decimal Upcoming { get; set; }
    public List<OwnerBookingCard> Requests { get; set; } = [];
    public List<OwnerBookingCard> Today { get; set; } = [];
    public List<OwnerSpaceCard> Spaces { get; set; } = [];
    public List<OwnerServiceCard> Services { get; set; } = [];
    public List<OwnerChartPoint> Earnings { get; set; } = [];
}
public sealed record OwnerBookingCard(int Id, string Guest, string Space, DateOnly Date,
    TimeOnly? Start, TimeOnly? End, string Duration, string Status, string Payment, decimal Total, byte[] Version);
public sealed record OwnerSpaceCard(int Id, string Name, string City, string Status, int Units);
public sealed record OwnerServiceCard(int Id, string Space, string Service, string Unit, string Status);
public sealed record OwnerChartPoint(string label, decimal value);
public sealed class OwnerDecisionRequest
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required, RegularExpression("^(approve|decline)$")] public string Decision { get; set; } = "";
    [Required, StringLength(16)] public string Version { get; set; } = "";
}
