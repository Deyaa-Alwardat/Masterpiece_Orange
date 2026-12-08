namespace NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

public class SubscriptionIndexViewModel
{
    public IReadOnlyList<SubscriptionPlanResponse> Plans { get; set; } = [];
    public IReadOnlyList<SubscriptionResponse> Subscriptions { get; set; } = [];
}
