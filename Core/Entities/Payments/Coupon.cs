namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class Coupon
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int OfferId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Status { get; set; } = "unused";
    public DateOnly? ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
