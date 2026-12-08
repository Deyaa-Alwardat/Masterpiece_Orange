using NEXUS_Masterpiece_Orange.Areas.Common.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
public sealed class MemberReviewsPage : MemberBookingsPage
{
 public MemberReviewsPage() { Title="My reviews"; Subtitle="Share your experience after a completed booking or expert session."; }
 public List<MemberReviewRow> Reviews { get; set; }=[];
 public List<MemberReviewTarget> Targets { get; set; }=[];
 public CreateReviewRequest Form { get; set; }=new();
 public string? Error { get; set; }
 public int Page { get; set; }=1;
 public bool HasNext { get; set; }
}
public sealed record MemberReviewTarget(string Key,string Name,string Reference);
public sealed record MemberReviewRow(int Id,string Name,string Kind,int TargetId,byte Rating,string? Comment,DateTime CreatedAt);
