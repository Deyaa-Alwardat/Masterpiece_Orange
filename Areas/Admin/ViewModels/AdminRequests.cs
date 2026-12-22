using System.ComponentModel.DataAnnotations;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public class ApprovalDecisionRequest
{
    [Required, RegularExpression("^(approved|rejected)$")]
    public string Decision { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Note { get; set; }
}

public class ChangeAccountRequest
{
    [Required, RegularExpression("^(user|expert|owner|company|admin)$")]
    public string Role { get; set; } = string.Empty;

    [Required, RegularExpression("^(active|pending|suspended)$")]
    public string Status { get; set; } = string.Empty;
}

public record AdminApprovalResponse(
    int Id, int SubmittedBy, string SubmittedByName, string Kind,
    int? SpaceId, int? ExpertId, int? CompanyId, string? ItemName,
    string Status, DateTime SubmittedAt, string? Note, string? DocType,
    IReadOnlyList<AdminApprovalDocumentResponse> Documents);

public record AdminApprovalDocumentResponse(int Id, string FileName, string? MimeType, int? SizeBytes, string? DocumentType = null);

public record AdminUserResponse(int Id, string Name, string Email, string Role, string Status, DateTime CreatedAt);

public record AdminAuditResponse(int Id, string Action, string? Detail, DateTime CreatedAt);
public record AdminDashboardResponse(decimal Gmv, decimal Revenue, int Bookings, int Consultations,
    int Members, int Owners, int Experts, int Companies, int Spaces, int PendingApprovals,
    int PendingPayouts, int OpenSupport, IReadOnlyList<AdminAuditResponse> Audit,
    IReadOnlyDictionary<string, int> BookingsByStatus, IReadOnlyDictionary<string, int> ConsultationsByStatus);
public record AdminFinanceRow(string Id, string Kind, DateOnly Date, decimal Gross, decimal Cut, string Who, string Status);
