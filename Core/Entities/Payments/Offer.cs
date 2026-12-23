namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class Offer
{
    public int Id { get; set; }
    public int? SpaceId { get; set; }
    public int? ExpertId { get; set; }
    public string? Code { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string RecipientRole { get; set; } = "user";
    public int? CreatedByProviderUserId { get; set; }
    public string Audience { get; set; } = "public";
    public string DiscountType { get; set; } = string.Empty;
    public decimal DiscountValue { get; set; }
    public decimal MaxDiscount { get; set; } = 0m;
    public decimal MinSpend { get; set; } = 0m;
    public string AppliesTo { get; set; } = "any";
    public string ProviderType { get; set; } = "nexus";
    public int? PointsCost { get; set; }
    public int PerUserLimit { get; set; } = 1;
    public int TotalLimit { get; set; } = 0;
    public int MinCompletedBookings { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public DateOnly? ExpiresAt { get; set; }
}
