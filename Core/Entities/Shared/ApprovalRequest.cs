namespace NEXUS_Masterpiece_Orange.Core.Entities.Shared;

public class ApprovalRequest
{
    public int Id { get; set; }
    public int SubmittedBy { get; set; }
    public int? DecidedBy { get; set; }
    public int? SpaceId { get; set; }
    public int? ExpertId { get; set; }
    public int? CompanyId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string? DocType { get; set; }
    public string Status { get; set; } = "pending";
    public string? Note { get; set; }
    public DateTime SubmittedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
}
