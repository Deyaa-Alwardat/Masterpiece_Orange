using NEXUS_Masterpiece_Orange.Areas.Payments.ViewModels;
namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
public sealed class MemberPassPage : MemberBookingsPage
{
 public MemberPassPage(){Title="NEXUS Pass";Subtitle="Your points, personal coupons and rewards, in one place.";}
 public PassSnapshotResponse? Snapshot {get;set;}
 public string Tab {get;set;}="rewards";
 public int Page {get;set;}=1;
 public int Pages {get;set;}=1;
 public IReadOnlyList<OfferResponse> Offers {get;set;}=[];
 public IReadOnlyList<CouponResponse> Coupons {get;set;}=[];
 public IReadOnlyList<PointsLedgerResponse> Ledger {get;set;}=[];
 public Dictionary<int,string> Tokens {get;set;}=[];
}
public sealed record PassRedemptionReview(int UserId,string Stamp,int OfferId,int CouponCount,string Terms,DateTime ExpiresAt);
