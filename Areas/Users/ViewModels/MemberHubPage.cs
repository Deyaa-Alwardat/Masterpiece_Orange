namespace NEXUS_Masterpiece_Orange.Areas.Users.ViewModels;
public sealed class MemberHubPage : MemberBookingsPage
{
 public MemberHubPage(){Title="All pages";Subtitle="Everything in your account, clearly organised.";}
 public string Q {get;set;}="";
 public string Group {get;set;}="all";
 public int Unread {get;set;}
 public IReadOnlyList<MemberHubLink> Links {get;set;}=[];
 public static IReadOnlyList<MemberHubLink> Directory {get;} = [
  new("work","Dashboard","Your upcoming reservations, balance and account shortcuts.","/Users/Dashboard","grid","ملخص لوحة التحكم الرئيسية"),
  new("work","Plan my day","Plan a workspace visit and expert session around your group and budget.","/Users/Planner","spark","خطط يومي ذكاء اصطناعي اولاما ميزانية فريق"),
  new("work","My bookings","Track workspace bookings, expert sessions and payments.","/Users/Bookings","calendar","حجوزاتي جلسات مواعيد دفع"),
  new("work","My reports","See personal bookings and download your report.","/Users/Reports","chart","reports export Excel تقارير تقرير"),
  new("work","Messages","Conversations with your workspace owners and experts.","/Users/Messages","chat","رسائل محادثات تواصل"),
  new("work","Expert matching","Describe your goal and compare suitable experts.","/pages/experts.html","spark","مطابقة الخبراء بحث استشارة"),
  new("personal","Saved","Return to workspaces and experts you saved.","/Users/Saved","heart","محفوظات مفضلة مساحات خبراء"),
  new("personal","My reviews","Review completed reservations and see your published feedback.","/Users/Reviews","star","تقييماتي مراجعات آراء"),
  new("personal","Offers & rewards","Your NEXUS Pass points, rewards and personal coupons.","/Users/Pass","star","نقاط مكافآت كوبونات بطاقة"),
  new("account","Wallet & payments","Your balance, transactions and payment receipts.","/Users/Wallet","wallet","محفظة رصيد دفع مدفوعات إيصالات"),
  new("account","My profile","Update your photo, name and contact information.","/Users/Profile","user","بروفايل ملفي الشخصي صورة اسم"),
  new("account","Settings","Password, preferences and browser notifications.","/Users/Settings","settings","إعدادات كلمة المرور اشعارات إشعارات امان أمان"),
  new("account","Contact support","Send a support request and follow its reply.","/Users/Settings?section=support","help","دعم مساعدة شكوى تذكرة"),
  new("discover","Desk services","Explore services available during your workspace visit.","/pages/services.html","tools","خدمات قهوة طباعة ضيافة"),
  new("discover","Explore spaces","Browse workspaces and reserve a desk or room.","/Spaces/Spaces","building","استكشاف مساحات مكاتب غرف حجز"),
  new("discover","Find an expert","Browse approved expert profiles and specialties.","/pages/experts.html","briefcase","دليل خبراء تخصص مهارات")
 ];
}
public sealed record MemberHubLink(string Group,string Label,string Description,string Href,string Icon,string Keywords);
