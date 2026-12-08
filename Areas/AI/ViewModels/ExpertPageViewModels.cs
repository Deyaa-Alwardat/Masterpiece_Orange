namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

public class ExpertSearchPageViewModel
{
    public string? Search { get; set; }
    public string? City { get; set; }
    public decimal? MaxPrice { get; set; }
    public IReadOnlyList<ExpertResponse> Experts { get; set; } = [];
}

public class ExpertDetailsPageViewModel
{
    public ExpertResponse Expert { get; set; } = null!;
    public IReadOnlyList<ExpertSlotResponse> Slots { get; set; } = [];
}

public class ExpertProfilePageViewModel : SaveExpertProfileRequest
{
    public string SkillsText { get; set; } = string.Empty;
    public string? Status { get; set; }
}

public class ExpertAvailabilityPageViewModel
{
    public string SlotsText { get; set; } = string.Empty;
    public IReadOnlyList<ExpertAvailabilityResponse> Slots { get; set; } = [];
}
