namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public sealed class JoPaccTransaction
{
    public int Id { get; set; }
    public Guid RequestId { get; set; }
    public string TransactionReference { get; set; } = "";
    public int UserId { get; set; }
    public int? CompanyId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public int? InvoiceId { get; set; }
    public string? SubscriptionPlanCode { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "JOD";
    public string Status { get; set; } = "pending";
    public string Mode { get; set; } = "Sandbox";
    public string DebtorAlias { get; set; } = "";
    public string CreditorIban { get; set; } = "";
    public string PurposeCode { get; set; } = "GDS";
    public string? MessageId { get; set; }
    public string? ConfirmationId { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int? WalletTransactionId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
