namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class Payout
{
    public int Id { get; set; }
    public Guid? ClientRequestId { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = "requested";
    public string? Note { get; set; }
    public string? PayPalRecipient { get; set; }
    public Guid? PayPalRequestKey { get; set; }
    public decimal? PayPalAmountUsd { get; set; }
    public string? PayPalMerchantId { get; set; }
    public string? PayPalBatchId { get; set; }
    public string? PayPalItemId { get; set; }
    public string? PayPalState { get; set; }
    public DateTime? PayPalApprovedAt { get; set; }
    public DateTime? PayPalNextCheckAt { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
