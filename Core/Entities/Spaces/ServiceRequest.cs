namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public class ServiceRequest
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int UnitId { get; set; }
    public int ServiceId { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = "open";
    public DateTime CreatedAt { get; set; }
}
