namespace NEXUS_Masterpiece_Orange.Core.Entities.Spaces;

public class Space
{
    public int Id { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public Guid? RequestId { get; set; }
    public int OwnerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public decimal DailyPrice { get; set; }
    public decimal HourlyPrice { get; set; }
    public string? Address { get; set; }
    public decimal? MapLatitude { get; set; }
    public decimal? MapLongitude { get; set; }
    public string? OpeningHours { get; set; }
    public bool InstantApproval { get; set; } = false;
    public decimal? RatingAvg { get; set; }
    public string? Description { get; set; }
    public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; }
}
