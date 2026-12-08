namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class SubscriptionPlan
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Currency { get; set; } = "JOD";
    public string BillingInterval { get; set; } = "month";
    public bool IsActive { get; set; } = true;
    public string? FeaturesJson { get; set; }
    public DateTime CreatedAt { get; set; }
}
