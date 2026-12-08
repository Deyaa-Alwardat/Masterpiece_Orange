namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed class AdminDashboardPage
{
    public string Name { get; init; } = "";
    public AdminDashboardResponse? Overview { get; init; }
    public string? LoadError { get; init; }
    public DateTime LoadedAt { get; init; } = DateTime.UtcNow;
}
