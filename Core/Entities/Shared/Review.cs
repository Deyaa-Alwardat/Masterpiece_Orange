namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class Review
{
    public int Id { get; set; }
    public int AuthorId { get; set; }
    public int? BookingId { get; set; }
    public int? ConsultationId { get; set; }
    public byte Rating { get; set; }
    public string? Tags { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}
