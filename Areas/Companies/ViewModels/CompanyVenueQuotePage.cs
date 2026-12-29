using System.ComponentModel.DataAnnotations;
using NEXUS_Masterpiece_Orange.Core.Entities.Spaces;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.Companies.ViewModels;

public sealed class VenueRequestForm
{
    [Required,StringLength(100,MinimumLength=4)] public string Title { get; set; }="";
    [Required,StringLength(60)] public string City { get; set; }="";
    [Required] public DateOnly? VisitDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool? SameHoursEachDay { get; set; }
    public TimeOnly? Starts { get; set; }
    public TimeOnly? Ends { get; set; }
    [Range(1,100)] public int People { get; set; }=4;
    public bool SingleRoom { get; set; }=true;
    [StringLength(650)] public string? Needs { get; set; }
}
public sealed class VenueOfferForm
{
    [Range(1,int.MaxValue)] public int RequestId { get; set; }
    [Range(1,int.MaxValue)] public int SpaceId { get; set; }
    [Required,StringLength(64,MinimumLength=64)] public string BriefVersion { get; set; }="";
    public List<int> UnitIds { get; set; }=[];
    public List<int> ServiceIds { get; set; }=[];
    [Range(typeof(decimal),"0.01","1000000")] public decimal BasePrice { get; set; }
    [Range(1,72)] public int ValidHours { get; set; }=24;
    [StringLength(650)] public string? Included { get; set; }
}
public sealed class CompanyVenueQuotePage
{
    public bool Owner { get; init; }
    public List<CompanyVenueRequest> Requests { get; set; }=[];
    public HashSet<int> EligibleRequestIds { get; set; }=[];
    public CompanyVenueRequest? Request { get; set; }
    public string? EditBlockReason { get; set; }
    public VenueRequestEditor? Editor { get; set; }
    public List<VenueOfferCard> Offers { get; set; }=[];
    public List<Space> Spaces { get; set; }=[];
    public WorkspaceDetailsPage? SelectedSpace { get; set; }
    public decimal FeePercent { get; set; }
    public int? InvoiceId { get; set; }
    public List<VenueBookedDay> BookedDays { get; set; }=[];
}
public sealed record VenueRequestEditor(VenueRequestForm Form, int? RequestId = null, string? BriefVersion = null);

public sealed record VenueOfferCard(CompanyVenueOffer Offer,string SpaceName);

public sealed record VenueBookedDay(int BookingId, DateOnly Date, int? InvoiceId, decimal Amount = 0,
    string State = "unknown", bool AwaitingReview = false)
{
    public bool IsOutstanding => State is "issued" or "overdue";
    public bool IsPaid => State == "paid";
    public string StateLabel => State switch
    {
        "paid" => "Paid", "cancelled" => "Cancelled", "overdue" when !AwaitingReview => "Overdue",
        "issued" or "overdue" when AwaitingReview => "Payment under review", "issued" => "Awaiting payment",
        _ => "Invoice unavailable"
    };
}