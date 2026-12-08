namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class PointsLedger
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public int? OfferId { get; set; }
    public int Points { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
