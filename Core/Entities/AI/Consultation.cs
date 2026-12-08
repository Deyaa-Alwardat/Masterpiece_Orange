namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public class Consultation
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public int UserId { get; set; }
    public int? CompanyId { get; set; }
    public string? BookedBy { get; set; }
    public string Payer { get; set; } = "user";
    public int? CouponId { get; set; }
    public decimal DiscountAmount { get; set; } = 0m;
    public int ExpertId { get; set; }
    public int? SpaceId { get; set; }
    public DateOnly SessionDate { get; set; }
    public TimeOnly SessionTime { get; set; }
    public string Mode { get; set; } = "online";
    public string? MeetingRoomCode { get; set; }
    public string Topic { get; set; } = string.Empty;
    public string Status { get; set; } = "requested";
    public decimal BaseFee { get; set; }
    public decimal ServiceFee { get; set; } = 0m;
    public decimal ExpertCommission { get; set; } = 0m;
    public decimal CancelPenalty { get; set; } = 0m;
    public string? CancellationReason { get; set; }
    public decimal TotalFee { get; set; }
    public string PaymentStatus { get; set; } = "unpaid";
    public string? PaymentMethod { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? PayBy { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
