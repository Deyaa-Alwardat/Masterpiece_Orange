using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;

namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class CompanyBookingPage
{
    public UserProfileResponse? Profile { get; set; }
    public int? CompanyId { get; set; }
    public string CompanyName { get; set; } = "";
    public string CompanyStatus { get; set; } = "missing";
    public bool CanBook => CompanyStatus == "approved";
    public string? Error { get; set; }
    public WorkspaceDirectoryPage Directory { get; set; } = new();
    public WorkspaceDetailsPage? Workspace { get; set; }
    public object? WorkspaceVisual { get; set; }
    public WorkspaceReviewPage? Review { get; set; }
    public CompanyBudgetImpact? BudgetImpact { get; set; }
    public BookingResponse? Receipt { get; set; }
    public WorkspaceSchedule? ReceiptSchedule { get; set; }
    public int? ReceiptPeople { get; set; }
    public bool ComplimentaryWaterIncluded { get; set; }
    public string? SpaceName { get; set; }
    public string? InvoiceNumber { get; set; }
    public int? InvoiceId { get; set; }
    public string? InvoiceStatus { get; set; }
    public bool InvoicePaymentPending { get; set; }
    public List<string> ReceiptUnits { get; set; } = [];
    public List<CompanyRecentReservation> Recent { get; set; } = [];
}
public sealed record CompanyRecentReservation(int Id, string SpaceName, string Status, DateTime CreatedAt);

public sealed record CompanyBudgetImpact(DateOnly Month, decimal Limit, decimal Committed, decimal Quote)
{
    public bool HasLimit => Limit > 0;
    public decimal Projected => Committed + Quote;
    public decimal Remaining => HasLimit ? Math.Max(0, Limit - Projected) : 0;
    public decimal OverBy => HasLimit ? Math.Max(0, Projected - Limit) : 0;
}