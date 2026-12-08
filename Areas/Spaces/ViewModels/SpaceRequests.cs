using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;

public class SaveSpaceRequest
{
    [Required, StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string Area { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string City { get; set; } = string.Empty;

    [Range(0, 100000)]
    public decimal DailyPrice { get; set; }

    [Range(0, 100000)]
    public decimal HourlyPrice { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }

    [StringLength(80)]
    public string? OpeningHours { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    public bool InstantApproval { get; set; }
}

public record SpaceResponse(
    int Id, string Name, string Area, string City, decimal DailyPrice,
    decimal HourlyPrice, decimal? Rating, string Status, string? Description);
