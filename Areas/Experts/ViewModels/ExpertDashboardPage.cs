using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Experts.ViewModels;

public sealed class ExpertDashboardPage
{
    public UserProfileResponse? Profile { get; set; }
    public string? LoadError { get; set; }
    public string Status { get; set; } = "missing";
    public int RequestsCount { get; set; }
    public int UpcomingCount { get; set; }
    public decimal Available { get; set; }
    public decimal EarnedThisMonth { get; set; }
    public decimal UpcomingEarnings { get; set; }
    public decimal? Rating { get; set; }
    public int ReviewsCount { get; set; }
    public List<ExpertSessionCard> Requests { get; set; } = [];
    public List<ExpertSessionCard> Upcoming { get; set; } = [];
    public List<ExpertFeedbackCard> Feedback { get; set; } = [];
    public List<ExpertChartPoint> Earnings { get; set; } = [];
    public List<ExpertChartPoint> Stars { get; set; } = [];
    public List<ExpertChartPoint> Formats { get; set; } = [];
}

public sealed record ExpertSessionCard(int Id, string Name, DateOnly Date, TimeOnly Time,
    string Mode, string Topic, string? Space, string Status, byte[] Version);
public sealed record ExpertFeedbackCard(byte Rating, string? Comment, DateTime CreatedAt);
public sealed record ExpertChartPoint(string label, decimal value);

public sealed class ExpertDecisionRequest
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required, RegularExpression("^(approve|decline)$")] public string Decision { get; set; } = "";
    [Required, StringLength(32)] public string Version { get; set; } = "";
}
