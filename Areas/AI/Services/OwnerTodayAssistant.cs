using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Classification sees questions only. Every fact and record link is built after authorization from the same overview service.
public static class OwnerTodayAssistant
{
    public static readonly string[] Focuses = ["all", "decisions", "services", "visits"];
    public static AssistantIntent? Match(string question)
    {
        var text = Regex.Replace(question.Normalize(NormalizationForm.FormD), @"\p{Mn}", "")
            .Replace('أ','ا').Replace('إ','ا').Replace('آ','ا').Replace('ى','ي').ToLowerInvariant();
        text = Regex.Replace(text, @"\s+", " ").Trim();
        bool Has(string pattern) => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        string? focus = Has(@"شو.*(موافقتي|قراري|مراجعتي)|ايش.*(موافقتي|قراري)|(?:طلبات|حجوزات).*(موافقتي|قرار|مراجعتي)|بانتظار موافقتي|(?:الطلبات|طلبات|الحجوزات|حجوزات).{0,30}(?:لازم ارد|بدي ارد|ارد عليها|ناطره ردي|بحاجه ردي|بدها ردي)|what needs my (approval|decision|review)|(?:approval|review) requests|(?:pending|awaiting|waiting).*(approval|decision|review)|my pending requests") ? "decisions"
            : Has(@"طلبات (?:خدمات )?المكاتب(?: المفتوحة)?|طلبات خدمات المكتب|طلبات الخدمات|desk service requests|open desk services|my desk services") ? "services"
            : Has(@"زيارات اليوم|زوار اليوم|حجوزات اليوم|today.?s (?:confirmed )?(visits|guests|bookings)|my visits today|paid bookings today") ? "visits"
            : Has(@"(?:شو|ايش|وش) عندي اليوم|ما الذي لدي اليوم|ملخص اليوم|اعرض يومي|show my day|my day overview|today.?s overview|what (?:do i have|is on my schedule) today") ? "all" : null;
        return focus is null ? null : new("owner_today", "upcoming", null, focus);
    }

    public static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account,
        AssistantRequest request, AssistantIntent intent, CancellationToken ct)
    {
        if (account.Role != "owner") throw new UnauthorizedAccessException();
        var page = await new OwnerTodayOverviewService(db).LoadAsync(account.Id, ct);
        var ar = request.Language == "ar"; string T(string en, string arabic) => ar ? arabic : en;
        var focus = Focuses.Contains(intent.Query) ? intent.Query! : "all";
        string Date(OwnerTodayBooking b) => b.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " · " +
            (b.Duration == "daily" ? T("Full day", "يوم كامل") : b.Start?.ToString("HH:mm") + " – " + b.End?.ToString("HH:mm"));
        string Deadline(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc,DateTimeKind.Utc),BookingTime.Jordan).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
        var reply = new AssistantReply {
            Intent = "owner_today", Kind = "account", Title = T("Today's Overview", "ملخّص اليوم"),
            Source = T("NEXUS saved workspace records · Amman time", "سجلات مساحاتك في NEXUS · بتوقيت عمّان"),
            Message = T("As of ", "حتى ") + page.AsOfAmman.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture) +
                T(" (Amman): ", " بتوقيت عمّان: ") +
                (focus == "decisions" ? T("Requests needing your decision: ", "طلبات تحتاج قرارك: ") + page.DecisionCount +
                    T(". Only active spaces and unexpired, unpaid requests before their start. Approved bookings awaiting payment are excluded.",
                      ". لمساحات نشطة، وطلبات غير مدفوعة لم تنتهِ مهلة مراجعتها أو يبدأ موعدها. الحجوزات الموافق عليها وبانتظار الدفع مستثناة.")
                : focus == "services" ? T("Desk service requests to handle: ", "طلبات خدمات المكاتب التي تحتاج متابعة: ") + page.ServiceCount +
                    T(". Open or in-progress requests from paid, confirmed or completed bookings.", ". طلبات مفتوحة أو قيد التنفيذ لحجوزات مدفوعة ومؤكدة أو مكتملة.")
                : focus == "visits" ? T("Today's paid, confirmed visits: ", "زيارات اليوم المدفوعة والمؤكدة: ") + page.VisitCount + "."
                : T("Needs your decision: ", "تحتاج قرارك: ") + page.DecisionCount + T(" · Paid visits today: ", " · زيارات اليوم المدفوعة: ") + page.VisitCount +
                    T(" · Desk services to handle: ", " · طلبات خدمات للمتابعة: ") + page.ServiceCount + ".") +
                T(" This is a read-only summary; open a record to review it.", " هذا ملخّص للقراءة فقط؛ افتح السجل لمراجعته."),
            Actions = [],
            Suggestions = []
        };
        if (focus is "all" or "decisions") {
            reply.Cards.Add(new(T("Needs your decision", "بانتظار قرارك"),
                page.DecisionCount == 0 ? T("You're all caught up. No eligible requests need your decision.", "كل شيء مُتابَع. لا توجد طلبات مؤهلة تحتاج قرارك الآن.") :
                T("Active spaces; review deadline and booking start have not passed.", "مساحات نشطة؛ مهلة المراجعة وبداية الحجز لم تمضيا."), page.DecisionCount.ToString(CultureInfo.InvariantCulture), null));
            foreach(var b in page.Decisions) reply.Cards.Add(new("B-"+b.Id+" · "+b.Guest, b.Space+" · "+Date(b) +
                (b.ReviewBy.HasValue ? " · "+T("Review by ", "راجع قبل ")+Deadline(b.ReviewBy.Value) : ""),
                T("Needs review", "يحتاج مراجعة"), new(T("View request", "افتح الطلب"),"/Owners/Bookings/Details/"+b.Id)));
        }
        if (focus is "all" or "visits") {
            reply.Cards.Add(new(T("Today's confirmed visits", "زيارات اليوم المؤكدة"),
                page.VisitCount == 0 ? T("No paid, confirmed visits today.", "لا توجد زيارات مدفوعة ومؤكدة اليوم.") :
                T("Today's date in Amman; paid and confirmed only.", "بتاريخ اليوم في عمّان؛ المدفوعة والمؤكدة فقط."), page.VisitCount.ToString(CultureInfo.InvariantCulture), null));
            foreach(var b in page.Visits) reply.Cards.Add(new("B-"+b.Id+" · "+b.Guest,b.Space+" · "+Date(b),
                T("Paid & confirmed", "مدفوع ومؤكد"),new(T("View booking", "افتح الحجز"),"/Owners/Bookings/Details/"+b.Id)));
        }
        if (focus is "all" or "services") {
            reply.Cards.Add(new(T("Desk services to handle", "طلبات خدمات للمتابعة"),
                page.ServiceCount == 0 ? T("No eligible open desk service requests.", "لا توجد طلبات خدمات مكاتب مفتوحة ومؤهلة.") :
                T("Open or in progress; paid booking still eligible.", "مفتوحة أو قيد التنفيذ؛ والحجز المدفوع ما زال مؤهلًا."),page.ServiceCount.ToString(CultureInfo.InvariantCulture),null));
            foreach(var r in page.Services) reply.Cards.Add(new("R-"+r.Id+" · "+r.Service,r.Space+" · "+r.Unit,
                r.Status=="progress"?T("In progress","قيد التنفيذ"):T("Open","مفتوح"),
                new(T("View service request","افتح طلب الخدمة"),"/Owners/Bookings/Details/"+r.Id+"?kind=service")));
        }
        if ((focus is "all" or "decisions") && page.DecisionCount > page.Decisions.Count ||
            (focus is "all" or "visits") && page.VisitCount > page.Visits.Count ||
            (focus is "all" or "services") && page.ServiceCount > page.Services.Count)
            reply.Message += T(" Showing the first five records per section; the counts include all eligible records.",
                " نعرض أول خمسة سجلات من كل قسم؛ والأعداد تشمل جميع السجلات المؤهلة.");
        return reply;
    }
}
