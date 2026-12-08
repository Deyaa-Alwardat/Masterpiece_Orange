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
    public DateTime RequestedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}
