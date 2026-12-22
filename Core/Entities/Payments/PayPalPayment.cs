namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

// Provider receipts are separate from the local payment simulation.
public sealed class PayPalPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int UserId { get; set; }
    public Guid RequestId { get; set; }
    public string SecurityStamp { get; set; } = "";
    public string Environment { get; set; } = "Sandbox";
    public string MerchantId { get; set; } = "";
    public int? CompanyInvoiceId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public decimal AmountJod { get; set; }
    public decimal AmountUsd { get; set; }
    public decimal UsdPerJod { get; set; }
    public string? OrderId { get; set; }
    public string? CaptureId { get; set; }
    public int? WalletTransactionId { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public DateTime NextCheckAt { get; set; } = DateTime.UtcNow.AddMinutes(1);
}
