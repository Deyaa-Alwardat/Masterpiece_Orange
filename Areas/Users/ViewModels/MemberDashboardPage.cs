using NEXUS_Masterpiece_Orange.Core.Entities.Payments;
namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
public sealed class MemberDashboardPage : MemberBookingsPage
{
 public MemberDashboardPage(){Title="Dashboard";Subtitle="Your next booking, account activity and useful shortcuts.";}
 public string PaymentTab {get;set;}="spaces";
 public int Upcoming {get;set;}
 public int AwaitingPayment {get;set;}
 public int UnreadMessages {get;set;}
 public int Saved {get;set;}
 public int Reviews {get;set;}
 public decimal Balance {get;set;}
 public List<MemberBookingItem> Next {get;set;}=[];
 public List<WalletTransaction> Activity {get;set;}=[];
}
