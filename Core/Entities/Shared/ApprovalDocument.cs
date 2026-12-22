namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class ApprovalDocument
{
    public int Id { get; set; }
    public int ApprovalId { get; set; }
    public string? DocumentType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string? MimeType { get; set; }
    public int? SizeBytes { get; set; }
    public string? StorageUrl { get; set; }
}
