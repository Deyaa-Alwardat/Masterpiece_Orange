using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;

public class CreateReviewRequest : IValidatableObject
{
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }

    [Range(1, 5)]
    public byte Rating { get; set; }

    [StringLength(200)]
    public string? Tags { get; set; }

    [StringLength(1000)]
    public string? Comment { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BookingId.HasValue == ConsultationId.HasValue)
            yield return new ValidationResult("Choose exactly one booking or consultation to review.", [nameof(BookingId), nameof(ConsultationId)]);
    }
}

public record ReviewResponse(int Id, int AuthorId, string AuthorName, byte Rating, string? Tags, string? Comment, DateTime CreatedAt);
