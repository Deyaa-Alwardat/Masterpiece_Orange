namespace NEXUS_Masterpiece_Orange.Core.Entities.AI;

public sealed class ConsultationNote
{
    public int ConsultationId { get; set; }
    public string? PreparationJson { get; set; }
    public string? PreparationSource { get; set; }
    public string RawNotes { get; set; } = "";
    public string? DraftJson { get; set; }
    public string? DraftModel { get; set; }
    public string? PublishedJson { get; set; }
    public int PublishedRevision { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
