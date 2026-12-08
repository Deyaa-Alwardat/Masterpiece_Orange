namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class WalletTransaction
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public int? WalletTopUpId { get; set; }
    public string Type { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Method { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
}
