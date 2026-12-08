namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

// Educational payments are kept separate from real provider payment attempts.
public sealed class SimulatedPayment
{
    public int Id { get; set; }
    public Guid RequestId { get; set; }
    public int UserId { get; set; }
    public string SecurityStamp { get; set; } = "";
    public string Provider { get; set; } = "";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "pending";
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public byte[]? TargetVersion { get; set; }
    public int? WalletTransactionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
