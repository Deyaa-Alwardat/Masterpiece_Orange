namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class OfferUse
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? CompanyId { get; set; }
    public int OfferId { get; set; }
    public int? CouponId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public string Code { get; set; } = string.Empty;
    public decimal DiscountAmount { get; set; }
    public string Status { get; set; } = "used";
    public DateTime CreatedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }
}
