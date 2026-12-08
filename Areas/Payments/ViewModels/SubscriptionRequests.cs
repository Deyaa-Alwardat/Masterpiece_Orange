using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class SubscribeRequest
{
    [Required, StringLength(30)]
    public string PlanCode { get; set; } = string.Empty;

    [Required, RegularExpression("^(wallet|invoice)$")]
    public string PaymentMethod { get; set; } = "wallet";

    [Range(1, int.MaxValue)]
    public int? CompanyId { get; set; }
}

public class SaveSubscriptionPlanRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "1000000")]
    public decimal Price { get; set; }

    [Required, RegularExpression("^(month|year)$")]
    public string BillingInterval { get; set; } = "month";

    [Required, RegularExpression("^[A-Z]{3}$")]
    public string Currency { get; set; } = "JOD";

    public bool IsActive { get; set; } = true;

    [StringLength(4000)]
    public string? FeaturesJson { get; set; }
}

public record SubscriptionPlanResponse(string Code, string Name, decimal Price, string Currency,
    string BillingInterval, bool IsActive, string? FeaturesJson);
public record SubscriptionResponse(int Id, int? CompanyId, string PlanCode, string PlanName,
    string Status, string Provider, DateTime PeriodStart, DateTime PeriodEnd, bool CancelAtPeriodEnd);
