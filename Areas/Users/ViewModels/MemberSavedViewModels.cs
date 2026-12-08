namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

public sealed class MemberSavedPage : MemberBookingsPage
{
    public MemberSavedPage() { Title = "Saved"; Subtitle = "Your shortlist of workspaces and experts, all in one place."; }
    public bool WithExperts { get; set; } = true;
    public int TotalCount { get; set; }
    public string Kind { get; set; } = "spaces";
    public string Q { get; set; } = "";
    public int Page { get; set; } = 1;
    public int SpaceCount { get; set; }
    public int ExpertCount { get; set; }
    public bool HasNext { get; set; }
    public List<MemberSavedItem> Items { get; set; } = [];
}
public sealed class MemberSavedItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Context { get; set; } = "";
    public bool Available { get; set; }
    public decimal Price { get; set; }
    public decimal? Rating { get; set; }
    public DateTime SavedAt { get; set; }
}
