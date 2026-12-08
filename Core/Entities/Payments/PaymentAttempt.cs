namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class PaymentAttempt
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public int? InvoiceId { get; set; }
    public int? SubscriptionId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? ExternalPaymentId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "JOD";
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
