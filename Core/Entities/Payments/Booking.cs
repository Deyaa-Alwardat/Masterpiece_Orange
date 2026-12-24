namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class Booking
{
    public int Id { get; set; }
    public Guid? RequestId { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public int UserId { get; set; }
    public int? CompanyId { get; set; }
    public string? BookedBy { get; set; }
    public string Payer { get; set; } = "user";
    public int? CouponId { get; set; }
    public decimal DiscountAmount { get; set; } = 0m;
    public int SpaceId { get; set; }
    public DateOnly BookingDate { get; set; }
    public string DurationType { get; set; } = "daily";
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public int? People { get; set; }
    public string Status { get; set; } = "pending";
    public decimal BaseFee { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal? ServiceFeeRate { get; set; }
    public decimal AddonsFee { get; set; } = 0m;
    public decimal TotalFee { get; set; }
    public decimal OwnerCommission { get; set; } = 0m;
    public string PaymentStatus { get; set; } = "unpaid";
    public string? PaymentMethod { get; set; }
    public decimal CancelPenalty { get; set; } = 0m;
    public string? CancellationReason { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? ReviewBy { get; set; }
    public DateTime? ReviewReminderSentAt { get; set; }
    public DateTime? PayBy { get; set; }
    public DateTime? PaidAt { get; set; }
    public bool NoShowRecoveryEligible { get; set; }
    public DateTime? NoShowDeadline { get; set; }
    public DateTime? NoShowRecoveredAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
