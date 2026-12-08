using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class CreateBookingRequest : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int SpaceId { get; set; }

    [Range(1, int.MaxValue)]
    public int? CompanyId { get; set; }
    public bool PersonalBooking { get; set; }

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

    [Required, MaxLength(20)]
    public List<int> ServiceIds { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (UnitIds is null || UnitIds.Any(x => x <= 0) || UnitIds.Distinct().Count() != UnitIds.Count)
            yield return new ValidationResult("Choose each valid desk or room only once.", [nameof(UnitIds)]);
        if (ServiceIds is null || ServiceIds.Any(x => x <= 0) || ServiceIds.Distinct().Count() != ServiceIds.Count)
            yield return new ValidationResult("Choose each valid add-on only once.", [nameof(ServiceIds)]);
    }
}

public record BookingResponse(
    int Id,
    int SpaceId,
    DateOnly BookingDate,
    string Status,
    string PaymentStatus,
    decimal BaseFee,
    decimal ServiceFee,
    decimal AddonsFee,
    decimal TotalFee,
    DateTime? PayBy,
    decimal CancelPenalty,
    string? CancellationReason);
