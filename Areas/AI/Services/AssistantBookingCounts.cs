using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AssistantBookingCounts
{
    internal sealed class Item { public int Id { get; init; } public bool Session { get; init; } public DateOnly Date { get; init; } public TimeOnly? Time { get; init; } public string Status { get; init; } = ""; public string Payment { get; init; } = ""; }

    internal static bool IsCountConfirmation(string prompt)
    {
        var q = PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(prompt)).Trim(' ', '?', '؟', '.', '!');
        return Regex.IsMatch(q, @"^(?:(?:يعني\s+)?(?:بس|فقط|لحاله|only|just)\s*(?:[0-9٠-٩۰-۹]{1,8}|واحد[هة]?|اثنين|ثنين|صفر|one|two|zero)|(?:متاكد|اكيد|عنجد|معقول|are you sure))$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    internal static bool IsAdminCount(string prompt) => Regex.IsMatch(PlatformGuide.Clean(prompt).Trim(' ', '?', '؟', '.'),
        @"^(?:(?:طيب|طب)\s+)?(?:كم|قديش|عدد|شو عدد|احصيلي)\s+(?:عدد\s+)?(?:الحجوزات|حجوزات|حجز|الجلسات|جلسات|جلس[هة])(?:\s+(?:عنا|في المنص[هة]|بالمنص[هة]|عندي|كلها|نشط[هة]|خبراء|الخبراء|المساحات))?$|^(?:how many|count(?: of)?)\s+(?:(?:workspace|expert|platform)\s+)?(?:bookings|reservations|sessions)(?: are there| do we have| do i have)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static async Task<AssistantReply> AdminAsync(NexusDbContext db, AssistantRequest request, CancellationToken ct)
    {
        bool ar = request.Language == "ar"; string T(string en,string arabic)=>ar?arabic:en;
        var q=PlatformGuide.Clean(request.Prompt);
        var onlySessions=Regex.IsMatch(q,@"جلس|experts?|sessions?",RegexOptions.IgnoreCase);
        var onlySpace=Regex.IsMatch(q,@"مساح|workspace",RegexOptions.IgnoreCase);
        var spaces=db.Bookings.AsNoTracking().Where(b=>b.Status!="cancelled" && b.Status!="expired" && b.Status!="declined");
        var sessions=db.Consultations.AsNoTracking().Where(s=>s.Status!="cancelled" && s.Status!="expired" && s.Status!="declined");
        var list=spaces.Select(b=>new Item { Id=b.Id, Session=false, Date=b.BookingDate, Time=b.StartTime, Status=b.Status, Payment=b.PaymentStatus });
        var meetings=sessions.Select(s=>new Item { Id=s.Id, Session=true, Date=s.SessionDate, Time=s.SessionTime, Status=s.Status, Payment=s.PaymentStatus });
        var reply=new AssistantReply { Intent="admin_booking_count", Source=T("Verified platform booking records","سجلات الحجوزات الفعلية في NEXUS") };
        if (request.CountDates)
        {
            await AddDatesAsync(reply, onlySessions ? meetings : list, "admin", ar, ct, onlySessions || onlySpace ? null : meetings);
            return reply;
        }
        var nSpace=onlySessions?0:await spaces.CountAsync(ct);
        var nSession=onlySpace?0:await sessions.CountAsync(ct);
        reply.Message=onlySessions?T($"There are {nSession} expert bookings.", $"في {nSession} حجز لجلسات الخبراء.")
            :onlySpace?T($"There are {nSpace} workspace bookings.", $"في {nSpace} حجز للمساحات.")
            :T($"There are {nSpace+nSession} bookings: {nSpace} workspace bookings and {nSession} expert sessions.",
                $"في {nSpace+nSession} حجوزات: {nSpace} للمساحات و{nSession} لجلسات الخبراء.");
        reply.Message+=T(" Cancelled, expired and declined records are not included.", " العدد ما بشمل الملغية أو المنتهية أو المرفوضة.");
        return reply;
    }

    internal static async Task AddDatesAsync(AssistantReply reply, IQueryable<Item> query, string role, bool ar, CancellationToken ct, IQueryable<Item>? additional = null)
    {
        string T(string en,string arabic)=>ar?arabic:en;
        var items=await query.OrderBy(x=>x.Date).ThenBy(x=>x.Time).ThenBy(x=>x.Session).ThenBy(x=>x.Id).Take(9).ToListAsync(ct);
        if (additional is not null)
        {
            items.AddRange(await additional.OrderBy(x=>x.Date).ThenBy(x=>x.Time).ThenBy(x=>x.Id).Take(9).ToListAsync(ct));
            items = items.OrderBy(x=>x.Date).ThenBy(x=>x.Time).ThenBy(x=>x.Session).ThenBy(x=>x.Id).Take(9).ToList();
        }
        if (items.Count==0)
        {
            reply.Message=T("There are no matching bookings in the count above, so there are no dates to list.",
                "ما في حجوزات ضمن العدد اللي حكينا عنه، فمش موجود تواريخ أعرضها.");
            return;
        }
        string Reference(Item x)=>(x.Session?"S-":"B-")+x.Id;
        string When(Item x)=>x.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+
            (x.Time is {} time? $"، {time:HH:mm}":T(" (full day)"," (يوم كامل)"));
        string State(Item x)=>x.Status switch {
            "requested" or "pending"=>T("Awaiting review","بانتظار الموافقة"),
            "approved" when x.Payment!="paid"=>T("Awaiting payment","بانتظار الدفع"),
            "confirmed" when x.Payment=="paid"=>T("Paid and confirmed","مدفوع ومؤكّد"),
            "completed" when x.Payment=="paid"=>T("Paid and completed","مدفوع ومكتمل"),
            "completed"=>T("Completed","مكتمل"),
            "confirmed"=>T("Confirmed","مؤكّد"),
            "approved"=>T("Approved","مقبول"), _=>T("Check details","راجعي التفاصيل")
        };
        string Link(Item x)=>role switch {
            "owner"=>"/Owners/Bookings/Details/"+x.Id,
            "expert"=>"/Experts/Meetings/Details/"+x.Id,
            "user"=>"/Users/Bookings/Details/"+x.Id+(x.Session?"?kind=sessions":"?kind=spaces"),
            _=>"/Admin/Management/Details/"+x.Id+(x.Session?"?kind=sessions":"?kind=bookings")
        };
        var first=items[0];
        reply.Message=items.Count==1
            ? T($"The booking in that count is {Reference(first)}: {When(first)} (Amman time).",
                $"الحجز اللي حكينا عنه {Reference(first)} موعده {When(first)} بتوقيت عمّان.")
            : T("Here are the dates of the bookings from that count (Amman time).","هاي مواعيد الحجوزات اللي حسبناها، بتوقيت عمّان.");
        if(items.Count>8)
            reply.Message+=T(" Showing the first eight; you can ask for a narrower period."," بعرض أول 8؛ بتقدري تسألي عن فترة أضيق.");
        foreach (var x in items.Take(8))
            reply.Cards.Add(new(Reference(x),When(x),State(x),new(T("Open details","فتح التفاصيل"),Link(x))));
    }
}

