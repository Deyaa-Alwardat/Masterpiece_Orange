namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;
// Only masked demo identifiers and short-lived verification material are persisted.
public sealed class SimulatedPaymentVerification
{
    public int PaymentId { get; set; }
    public Guid RequestId { get; set; }
    public Guid Nonce { get; set; }
    public byte[]? CodeHash { get; set; }
    public string? ProtectedDemoCode { get; set; }
    public string MaskedAccount { get; set; } = "";
    public string Outcome { get; set; } = "succeeded";
    public string Status { get; set; } = "active";
    public int Attempts { get; set; }
    public int Resends { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime NextSendAt { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
