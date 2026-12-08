using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class BookingFormViewModel
{
    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Required, MinLength(1), MaxLength(20)]
    public List<int> UnitIds { get; set; } = [];

    [Required]
    public DateOnly BookingDate { get; set; }

    [Required, RegularExpression("^(daily|hourly)$")]
    public string DurationType { get; set; } = "daily";

    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }

    [Range(1, 100)]
    public int? People { get; set; }

    public string SpaceName { get; set; } = string.Empty;
    public IReadOnlyList<UnitOptionViewModel> Units { get; set; } = [];
}

public record UnitOptionViewModel(int Id, string Name, int Capacity, decimal PricePerDay);

public record OwnerBookingPageItem(int Id, string SpaceName, DateOnly BookingDate, string Status,
    string PaymentStatus, decimal TotalFee, TimeOnly? StartTime, TimeOnly? EndTime);
