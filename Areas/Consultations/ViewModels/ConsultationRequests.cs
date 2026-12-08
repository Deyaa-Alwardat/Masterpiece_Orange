using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Consultations.ViewModels;

public class CreateConsultationRequest
{
    [Range(1, int.MaxValue)]
    public int ExpertId { get; set; }

    public DateOnly SessionDate { get; set; }
    public TimeOnly SessionTime { get; set; }

    [Required, RegularExpression("^(online|space)$")]
    public string Mode { get; set; } = "online";

    [Range(1, int.MaxValue)]
    public int? SpaceId { get; set; }

    [Range(1, int.MaxValue)]
    public int? CompanyId { get; set; }

    [Required, StringLength(300, MinimumLength = 3)]
    public string Topic { get; set; } = string.Empty;
}

public record ConsultationResponse(int Id, int ExpertId, int? SpaceId, DateOnly SessionDate, TimeOnly SessionTime,
    string Mode, string Topic, string Status, decimal TotalFee, string PaymentStatus, DateTime? PayBy,
    decimal CancelPenalty, string? CancellationReason);
