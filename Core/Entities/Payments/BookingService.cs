namespace NEXUS_Masterpiece_Orange.Core.Entities.Payments;

public class BookingService
{
    public int BookingId { get; set; }
    public int ServiceId { get; set; }
    public decimal Price { get; set; } = 0m;
}
