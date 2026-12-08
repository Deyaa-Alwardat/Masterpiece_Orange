using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;

public class SaveExpertProfileRequest
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Bio { get; set; }

    [Range(typeof(decimal), "1", "10000")]
    public decimal HourlyRate { get; set; }

    [Range(1, int.MaxValue)]
    public int? HomeSpaceId { get; set; }

    [MaxLength(20)]
    public List<string> Skills { get; set; } = [];
}

public class SaveExpertAvailabilityRequest
{
    [Required, MinLength(1), MaxLength(100)]
    public List<ExpertAvailabilitySlotRequest> Slots { get; set; } = [];
}

public class ExpertAvailabilitySlotRequest
{
    [Range(0, 6)]
    public byte Weekday { get; set; }

    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    [Required, RegularExpression("^(space|online)$")]
    public string Mode { get; set; } = "online";

    [Range(1, int.MaxValue)]
    public int? SpaceId { get; set; }
}

public record ExpertResponse(int Id, string Name, string Title, string? Bio, string? City, decimal HourlyRate,
    decimal? RatingAvg, int SessionsCount, int? HomeSpaceId, IReadOnlyList<string> Skills, string Status);
public record ExpertAvailabilityResponse(int Id, byte Weekday, TimeOnly StartTime, TimeOnly EndTime,
    string Mode, int? SpaceId);
public record ExpertSlotResponse(DateOnly Date, TimeOnly Time, bool Taken);
