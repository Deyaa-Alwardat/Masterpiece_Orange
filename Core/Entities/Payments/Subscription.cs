namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class Subscription
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public int? CompanyId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string Status { get; set; } = "pending";
    public string Provider { get; set; } = string.Empty;
    public string? ExternalSubscriptionId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
