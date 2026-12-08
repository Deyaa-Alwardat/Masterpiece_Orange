using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanySavedPage
{
    public CompanyBookingPage Account { get; set; } = new();
    public MemberSavedPage Saved { get; set; } = new();
    public int Pages => Math.Max(1, (int)Math.Ceiling(Saved.TotalCount / 8.0));
    public string PickerKind { get; set; } = "spaces";
    public string PickerSearch { get; set; } = "";
    public int PickerPage { get; set; } = 1;
    public int PickerTotal { get; set; }
    public int PickerPages => Math.Max(1, (int)Math.Ceiling(PickerTotal / 8.0));
    public List<CompanySavedCandidate> Candidates { get; set; } = [];
    public CompanySavedCandidate? Selected { get; set; }
    public string? Error { get; set; }
}

public sealed class CompanySavedCandidate
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Context { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? Rating { get; set; }
    public bool IsSaved { get; set; }
}
