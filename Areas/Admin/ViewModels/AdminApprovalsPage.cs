using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Core.Entities.AI;

namespace NEXUS_Masterpiece_Orange.Areas.Admin.ViewModels;

public sealed class AdminApprovalsQuery
{
    [RegularExpression("^(pending|reviewed)$")] public string Tab { get; set; } = "pending";
    [RegularExpression("^(space|expert|company|verification|removal)$")] public string? Kind { get; set; }
    [StringLength(100)] public string? Search { get; set; }
    [Range(1, 1000000)] public int Page { get; set; } = 1;
}
public sealed record ApprovalFileCard(int Id, string Name, string? MimeType, int? Size, string? DocumentType);
public sealed record ApprovalFact(string Label, string? Value);
public sealed class ApprovalCard
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";
    public string Status { get; set; } = "";
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Title { get; set; }
    public string? Note { get; set; }
    public string? DocumentType { get; set; }
    public bool IsRemoval => Kind == "space" && DocumentType == NEXUS_Masterpiece_Orange.Areas.Owners.Services.WorkspaceRemovalRules.DocumentType;
    public DateTime Submitted { get; set; }
    public DateTime? Decided { get; set; }
    public string? Reviewer { get; set; }
    public string? DecisionNote { get; set; }
}
public sealed class AdminApprovalsPage
{
    public string Name { get; set; } = "";
    public AdminApprovalsQuery Query { get; set; } = new();
    public int Pending { get; set; }
    public int Reviewed { get; set; }
    public int Total { get; set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / 12.0));
    public List<ApprovalCard> Records { get; set; } = [];
    public ApprovalCard? Record { get; set; }
    public List<ApprovalFact> Facts { get; set; } = [];
    public List<ApprovalFileCard> Files { get; set; } = [];
    public string? PortfolioUrl { get; set; }
    public ApprovalWorkspaceDetails? Workspace { get; set; }
    public ApprovalExpertDetails? Expert { get; set; }
    public int? RelatedVerification { get; set; }
    public string? VerificationStatus { get; set; }
    public bool CanApprove { get; set; }
    public bool CanReview { get; set; }
    public string? ApprovalIssue { get; set; }
    public string? EditToken { get; set; }
    public string? ConfirmToken { get; set; }
    public string? Decision { get; set; }
    public string? Note { get; set; }
    public string? Error { get; set; }
    public static readonly string[] Kinds = ["space", "expert", "company", "verification", "removal"];
    public static string KindLabel(string kind) => kind switch
    { "removal" => "Workspace removal request", "space" => "Workspace application", "expert" => "Expert application", "company" => "Company application", "verification" => "Verification documents", _ => kind };
}
public sealed record ApprovalContact(string? Phone, string? City, string? Bio, bool HasAvatar);
public sealed record ApprovalImage(int Id, string Kind, string Revision, bool IsCover = false);
public sealed record ApprovalExtra(string Name, decimal Price);
public sealed record ApprovalPeriod(byte Weekday, TimeOnly Start, TimeOnly End, string Mode, int? SpaceId, string? Place);
public sealed class ApprovalWorkspaceDetails
{
    public Space Listing { get; set; } = null!;
    public ApprovalContact Contact { get; set; } = null!;
    public List<Unit> Units { get; set; } = [];
    public List<string> Amenities { get; set; } = [];
    public List<ApprovalExtra> Extras { get; set; } = [];
    public List<ApprovalImage> Images { get; set; } = [];
    public SpaceFloorPlan? Floor { get; set; }
    public object? Visual { get; set; }
}
public sealed class ApprovalExpertDetails
{
    public Expert Profile { get; set; } = null!;
    public ApprovalContact Contact { get; set; } = null!;
    public List<string> Skills { get; set; } = [];
    public List<ApprovalPeriod> Availability { get; set; } = [];
    public string? HomeSpace { get; set; }
}
public sealed class ReviewAdminApproval : IValidatableObject
{
    [Required, StringLength(4096)] public string Token { get; set; } = "";
    [Required, RegularExpression("^(approved|rejected)$")] public string Decision { get; set; } = "";
    [StringLength(200)] public string? Note { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Decision == "rejected" && (Note?.Trim().Length ?? 0) < 3) yield return new("Enter a rejection reason of at least three characters.");
        if (Note?.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t')) == true)
            yield return new("The review note contains invalid characters.");
    }
}
