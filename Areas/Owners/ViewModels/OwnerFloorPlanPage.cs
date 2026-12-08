using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;

public sealed class OwnerFloorPlanPage
{
    public UserProfileResponse? Profile { get; set; }
    public string SpaceName { get; set; } = "";
    public string? Error { get; set; }
    public bool Conflict { get; set; }
    public OwnerFloorPlanEdit Edit { get; set; } = new();
    public List<OwnerFloorUnit> Units { get; set; } = [];
}
public sealed record OwnerFloorUnit(int Id, string Code, string Name, string Type, string? Zone, int Capacity, bool Blocked);
public sealed class OwnerFloorPlanEdit
{
    [Range(1,int.MaxValue)] public int SpaceId { get; set; }
    [Required, StringLength(16)] public string Version { get; set; } = "";
    [Range(1,int.MaxValue)] public int ImageId { get; set; }
    [Range(typeof(decimal),"10","100")] public decimal Width { get; set; } = 24;
    [Range(typeof(decimal),"8","100")] public decimal Depth { get; set; } = 16;
    [Required, MinLength(1), MaxLength(200)] public List<OwnerFloorPosition> Positions { get; set; } = [];
}
public sealed class OwnerFloorPosition
{
    [Range(1,int.MaxValue)] public int UnitId { get; set; }
    [Required, StringLength(16)] public string Version { get; set; } = "";
    [Required, Range(typeof(decimal),"0","1")] public decimal? X { get; set; }
    [Required, Range(typeof(decimal),"0","1")] public decimal? Y { get; set; }
}
