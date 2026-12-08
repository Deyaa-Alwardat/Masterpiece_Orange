using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

public class SpacesIndexViewModel
{
    public string? Search { get; init; }
    public IReadOnlyList<Space> Spaces { get; init; } = [];
}
