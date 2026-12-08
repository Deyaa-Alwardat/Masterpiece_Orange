namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class WalletTopUp
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = "transfer";
    public string Reference { get; set; } = string.Empty;
    public string Status { get; set; } = "requested";
    public int? ResolvedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
