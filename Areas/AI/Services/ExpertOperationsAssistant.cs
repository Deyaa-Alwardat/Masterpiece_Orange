using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Consultations.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class ExpertOperationsAssistant
{
    private const string RefPattern = @"(?<![\p{L}\d])(?:ex|s|session|جلسة)\s*[-–—#]?\s*(?<id>[0-9٠-٩۰-۹]{1,9})(?!\d)";
    internal static readonly string[] Topics = ["summary","next","sessions_range","calendar","slots","requests","waiting","count","earnings","review","visibility","rate"];
    private static string Clean(string q) => OwnerWorkspaceAssistant.Clean(q).Replace("حجواز", "حجوز", StringComparison.Ordinal);
    private static bool Has(string q, string regex) => Regex.IsMatch(q, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    internal static bool MatchExplicitSessionReference(string prompt) => Has(Clean(prompt), RefPattern);
    internal static AssistantIntent? Match(AssistantRequest request)
    {
        var q = Clean(request.Prompt);
        bool H(string regex) => Has(q, regex);
        var financial = H(@"نسب[هة]|عمول|حصتي|نصيبي|بيبقى|بضل|بصفي|ارباح|اربح|بربح|ربحت|سحب|اسحب|محفظ|دخل|دفعت|دفع|fee|share|cut|commission|net|earn|withdraw|paid|payout|balance|rate|percent");
        var workflow = H(@"كيف|خطوات|من وين|وين بلاقي|how (?:do|can|to|should)|where can");
        var session = H(@"جلس[ةهاتي]|جلسات|استشار|موعد|مواعيد|حجز|حجوز|sessions?|consultation|booking");
        var count = H(@"كم+|قديش|قدش|عدد|how many|count");
        var rate = H(@"نسب[هة]|عمول|حصتي|نصيبي|commission|share|percent|rate|كم.{0,15}(?:منص[هة]|nexus).{0,18}(?:اخذ|خصم|take)|بخصم|بتاخذ|بتوخد|بتوخذ");
        AssistantIntent Data(string topic) => new("expert_ops", "upcoming", null, topic);
        if (H(@"^(?:(?:شو+|ايش|ما|what(?:.s| is))\s+(?:هو\s+)?(?:اسمي|my name)|احكيلي اسمي|احكي اسمي|my name)[؟?.!\s]*$"))
            return Data("name");
        if (!H(@"عميل|زبون|مشارك|another|customer|client|attendee") &&
            H(@"\bmy name\b|(?:^|\s)اسمي(?:\s|$|[?؟])|(?:اسمي|اسم\s+الحساب|الاسم\s+المسجل).{0,22}(?:حساب|بروفايل|مستخدم|مسجل|ظاهر|شو|ايش)|(?:name.{0,25}(?:registered|listed).{0,20}my profile)"))
            return Data("name");
        if (Has(q,RefPattern)) return Data("record");
        // Explicit read-only calendar phrases must win over generic availability guidance.
        var weekly = H(@"هالاسبوع|هالاسبوع|هاذ الاسبوع|هذا الاسبوع|الاسبوع الحالي|(?:ال|ل|لل)?اسبوع الجاي|(?:ال|ل|لل)?اسبوع القادم|(?:ال|ل|لل)?اسبوع المقبل|الاسبوع الماضي|الاسبوع اللي راح|الاسبوع الي راح|هالاسبوع|this week|next week|last week|current week");
        var ownCalendar = H(@"توافري|توفري|تواجدي|اوقات توفر|اوقات توافر|اوقات التوفر|اوقات التوافر|مواعيد التوفر|مواعيد توافري|وقت توافري|اوقاتي المتاح|جدول التوفر|جدول توافري|my availability|availability schedule|my available hours|my calendar");
        var askedCalendar = !H(@"كيف|اضيف|ضيف|اضاف|انش|عدل|احذف|شيل|غير|add|set|edit|remove|delete|change|how");
        if (ownCalendar && askedCalendar)
            return Data(DateIn(q, BookingTime.JordanNow) is not null || weekly ? "slots" : "calendar");
        var scheduleQuery = session && !workflow && !financial && !H(@"شو الفرق|what is|what are the rules|كيف|شرح|explain|الغي|كنسل|احجز|عدل|احذف|cancel|delete|reschedule");
        var datedFollowup = request.PreviousIntent is "expert_sessions_range" or "expert_next" or "expert_count"
            && !session && !financial && H(@"^(?:طيب\s*|و\s*|and\s*|what about\s*)?(?:هالاسبوع|الاسبوع|بكرا|بكره|اليوم|امبارح|بعد بكرا|يوم|بتاريخ|this week|next week|last week|tomorrow|today|yesterday|on |[0-9٠-٩])");
        if (!count && ((scheduleQuery && (weekly || HasDatedDay(q) || DateIn(q, BookingTime.JordanNow) is not null)) ||
            (datedFollowup && (weekly || HasDatedDay(q) || DateIn(q, BookingTime.JordanNow) is not null))))
            return Data("sessions_range");
        if (scheduleQuery && !count && H(@"كل الجلسات|كل جلساتي|جلساتي|جلسات عندي|جلسات اللي عندي|الجلسات اللي عندي|الجلسات عندي|جلسات قادمه|الجلسات القادمه|الجلسات الجايه|حجوزاتي|كل الحجوزات|حجوزات عندي|الحجوزات اللي عندي|الحجوزات الجايه|الحجوزات القادمه|my bookings|all bookings|show bookings|list bookings|upcoming bookings|my sessions|all sessions|show sessions|upcoming sessions|list sessions") &&
            !H(@"اقرب|اول|الجلسه الجايه|next session|nearest session|first session|طلب|طلبات|بانتظار|pending|requests?|waiting"))
            return Data("sessions_range");

        if (H(@"(?:اول|اقرب|الجاي|القادم).{0,22}(?:موعد|جلسه|استشاره)|(?:موعد|جلسه|استشاره).{0,22}(?:مؤكد|اقرب|الجاي|القادم)") &&
            !H(@"احجز|الغي|عدل|الغاء"))
            return Data("next");
        if (request.PreviousIntent is ("expert_next" or "expert_record" or "record_followup") &&
            H(@"^(?:(?:طيب|تمام|and|what about)\s*)?(?:و\s*)?(?:يوم|بتاريخ|تاريخ|on\b|[0-9٠-٩۰-۹]|بكرا|بكره|غدا|اليوم|الاحد|الاثنين|الثلاثاء|الاربعاء|الخميس|الجمعه|السبت|tomorrow|today)") &&
            (DateIn(q, BookingTime.JordanNow) is not null || HasDatedDay(q)))
            return Data("next");
        if (request.PreviousIntent=="expert_record" && H(@"^(?:طيب\s+)?و?\s*(?:ليش|وضحلي|احكيلي|why|explain|شو|كم|قديش|النسب[هة]).{0,26}$") && !H(@"اليوم|اسبوع|كل|الي|reviews?|month|week"))
            return Data("record");
        if (workflow && H(@"سحب|اسحب|withdraw|payout")) return new("guide","upcoming",null,"expert_payout");
        if (workflow && H(@"متاح|توفر|اضيف|اضاف|اجند|كالندر|تقويم|calendar|availability|hours")) return new("guide","upcoming",null,"expert_availability");
        if (workflow && session && H(@"وافق|اقبل|ارفض|approve|accept|decline")) return new("guide","upcoming",null,"expert_requests");
        if (workflow && H(@"تقرير|تقارير|reports?")) return new("guide","upcoming",null,"expert_report");
        if (workflow && H(@"ملاحظ|ملخص الجلس|notes|summary")) return new("guide","upcoming",null,"session");
        if (!workflow && H(@"ملاحظ|مهام|notes|tasks") && session && !H(@"خاصة|مسودة|private|draft"))
            return new("notes","recent",null);
        if (AssistantRecordFollowup.IsSharePercentage(request.Prompt) ||
            H(@"(?:حصه|حصة).{0,8}الخبير.{0,16}(?:السعر|جلسه)|(?:بتاخد|بتاخذ|بياخد|بياخذ|بخصم|بتخصم).{0,12}(?:مني|من الخبير).{0,12}(?:منص|نكسس)")) return Data("rate");
        if (rate && (H(@"عمول|حصتي|نصيبي|منص[هة]|nexus|platform|commission|share|session|جلس|سعر|rate|بتخصم|بخصم")
            || request.PreviousIntent is ("expert_rate" or "expert_earnings")) || H(@"سعر.{0,10}جلست|سعري|hourly rate|my prices?")) return Data("rate");
        if (H(@"تقييم|نجوم|rating|feedback|review") && !H(@"طلبات|approve|requests?")) return Data("review");
        if (H(@"ظاهر|منشور|ببين|بظهر|public|visible|listed|published") && H(@"حساب|بروفايل|اسم|خبير|بالموقع|profile|expert|directory")) return Data("visibility");
        if (!workflow && H(@"فاض[ية]|فضاوه|اوقات(?:ي|ي المتاحة)|متاح|شاغر|availability|available|free slots?") &&
            !H(@"سحب|رصيد|payout|withdraw|balance|ارباح"))
        {
            if (DateIn(q, BookingTime.JordanNow) is not null || H(@"حجز|للناس|bookable|free slots?|next slots?"))
                return Data("slots");
            return Data("calendar");
        }
        if (H(@"بانتظار الدفع|مستني الدفع|لسا.{0,10}ما دفع|awaiting payment|unpaid|waiting for payment") && (session || H(@"طلبات|عندي|my ")))
            return Data("waiting");
        if (H(@"طلب|طلبات|موافق|طلباتى|requests?|pending") && (session || H(@"عندي|موافقتي|شو لازم|my |what needs")))
            return Data("requests");
        if (financial && count && session && !H(@"ارباح|ربحت|صافي|مبلغ|withdraw|earn|how much")) return Data("count");
        if (!workflow && H(@"ارباح|اربح|ربحت|بربح|سحب|اسحب|محفظ|دخل[ي ]|رصيد|earnings?|withdraw|payout|balance")) return Data("earnings");
        if (session && count) return Data("count");
        if (H(@"ملخص|شو.{0,8}عندي.{0,7}اليوم|اعطيني وضعي|جدولي اليوم|overview|summary|my day|what.{0,12}today") && !H(@"ملاحظ|notes"))
            return Data("summary");
        if (session && (HasDatedDay(q) || H(@"القادم|الجاي|الجايه|اقرب|التالي|بكرا|اليوم|عندي|متى|اي ساع[ةه]|next|nearest|upcoming|today|tomorrow|my")))
            return Data("next");
        if (H(@"جدول|كالندر|تقويم|اوقات الدوام|weekly hours|schedule|calendar")) return Data("calendar");
        return null;
    }

    private static DateOnly? DateIn(string text, DateTime now)
    {
        var t = NumericDateText(text);
        var today = DateOnly.FromDateTime(now);
        if (Has(t, @"بعد بكرا|بعد بكره|بعد غد|day after tomorrow")) return today.AddDays(2);
        if (Has(t, @"بكرا|بكره|غدا|tomorrow")) return today.AddDays(1);
        if (Has(t, @"اليوم|\btoday\b")) return today;
        if (Has(t, @"مبارح|امبارح|امس|yesterday")) return today.AddDays(-1);
        var iso = Regex.Match(t, @"\b[0-9]{4}-[0-9]{2}-[0-9]{2}\b");
        if (iso.Success && DateOnly.TryParseExact(iso.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        var dayOfMonth=Regex.Match(t,@"(?<!\d)(?:(?:بتاريخ|تاريخ|يوم)\s*)?(?<day>\d{1,2})\s+(?:من\s+)?(?:هالشهر|الشهر(?:\s+(?<offset>الجاي|القادم|الماضي|اللي راح))?)");
        if(!dayOfMonth.Success) dayOfMonth=Regex.Match(t,@"(?:بتاريخ|تاريخ|يوم)\s*(?<day>\d{1,2})(?![\d/-])");
        if(dayOfMonth.Success && int.TryParse(dayOfMonth.Groups["day"].Value,out var dayNum))
        {
            var offset=dayOfMonth.Groups["offset"].Value switch {"الجاي" or "القادم"=>1,"الماضي" or "اللي راح"=>-1,_=>0};
            var month=today.AddMonths(offset);
            return dayNum>=1&&dayNum<=DateTime.DaysInMonth(month.Year,month.Month)?new DateOnly(month.Year,month.Month,dayNum):null;
        }
        var slash=Regex.Match(t,@"(?<!\d)(?<day>\d{1,2})/(?<month>\d{1,2})(?:/(?<year>\d{4}))?(?![\d/])");
        if(slash.Success)
        {
            var day=int.Parse(slash.Groups["day"].Value,CultureInfo.InvariantCulture);
            var month=int.Parse(slash.Groups["month"].Value,CultureInfo.InvariantCulture);
            var year=slash.Groups["year"].Success?int.Parse(slash.Groups["year"].Value,CultureInfo.InvariantCulture):today.Year;
            return year>=1 && month is >=1 and <=12 && day>=1 && day<=DateTime.DaysInMonth(year,month)
                ? new DateOnly(year,month,day):null;
        }
        var days = new[] {"الاحد|sunday","الاثنين|الثنين|monday","الثلاثا|tuesday","الاربعا|wednesday","الخميس|thursday","الجمعه|friday","السبت|saturday"};
        for(var i=0;i<days.Length;i++) if(Has(t,days[i])) return today.AddDays((i-(int)today.DayOfWeek+7)%7);
        return null;
    }

    private static string NumericDateText(string text) => Regex.Replace(Clean(text),@"[٠-٩۰-۹]",m=>
        ((char)('0'+CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());
    private static bool HasDatedDay(string q) => Has(NumericDateText(q),
        @"(?:بتاريخ|تاريخ|يوم)\s*\d|\b\d{1,2}\s+(?:من\s+)?(?:هالشهر|الشهر)|\b\d{4}-\d{2}-\d{2}\b|\b\d{1,2}/\d{1,2}\b");

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, PayoutService payouts, User account, AssistantRequest request, string? topic, CancellationToken ct)
    {
        if (account.Role!="expert" || account.Status!="active") throw new UnauthorizedAccessException();
        var expert=await db.Experts.AsNoTracking().Where(e=>e.UserId==account.Id && e.Status=="approved")
            .Select(e=>new {e.Id,e.HourlyRate}).SingleOrDefaultAsync(ct) ?? throw new UnauthorizedAccessException();
        var ar=request.Language=="ar"; string T(string en,string arabic)=>ar?arabic:en;
        string Money(decimal x)=>x.ToString("N2",CultureInfo.InvariantCulture)+" JOD";
        string Percent(decimal x)=>x.ToString("0.##",CultureInfo.InvariantCulture)+"%";
        var now=BookingTime.JordanNow; var today=DateOnly.FromDateTime(now); var time=TimeOnly.FromDateTime(now);
        var utc=TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(now,DateTimeKind.Unspecified),BookingTime.Jordan);
        var sessions=db.Consultations.AsNoTracking().Where(s=>s.ExpertId==expert.Id);
        var future=sessions.Where(s=>s.SessionDate>today || s.SessionDate==today && s.SessionTime>=time);
        var ready=future.Where(s=>s.Status=="confirmed" && s.PaymentStatus=="paid");
        var pending=future.Where(s=>s.Status=="requested" && s.PaymentStatus=="unpaid");
        var waiting=future.Where(s=>s.Status=="approved" && (s.PaymentStatus=="unpaid"||s.PaymentStatus=="invoiced") && (s.PayBy==null||s.PayBy>utc));
        var reply=new AssistantReply {Intent="expert_"+topic,Kind="account",Language=request.Language,Source=T("Your verified NEXUS expert records","سجلات حساب الخبير في NEXUS")};
        string Mode(string mode)=>mode=="online"?T("Online","أونلاين"):T("In person","حضوري");
        string State(string status,string payment,DateTime? deadline)=>status switch {
            "confirmed" when payment=="paid"=>T("Paid & confirmed","مدفوعة ومؤكّدة"),
            "completed"=>T("Completed","مكتملة"),
            "requested"=>T("Needs your review","بانتظار مراجعتك"),
            "approved" when deadline<=utc=>T("Payment deadline passed","انتهت مهلة الدفع"),
            "approved"=>T("Awaiting customer payment","بانتظار دفع العميل"),
            "cancelled"=>T("Cancelled","ملغية"),"declined"=>T("Declined","مرفوضة"),
            "expired"=>T("Expired","منتهية"),_=>T("Other status","حالة أخرى")
        };
        AssistantLink SessionLink(int id)=>new(T("Session details","تفاصيل الجلسة"),"/Experts/Meetings/Details/"+id);
        void Link(string en,string arabic,string path)=>reply.Actions.Add(new(T(en,arabic),path));
        string When(DateOnly date,TimeOnly slot)=>$"{date:yyyy-MM-dd} · {slot:HH:mm}";
        var cleaned=Clean(request.Prompt);

        if(topic=="name")
        {
            reply.Message=string.IsNullOrWhiteSpace(account.Name)
                ? T("There is no name recorded on your expert account.","ما في اسم مسجّل على حساب الخبير.")
                : T($"Your registered name is {account.Name}.",$"اسمك المسجّل بحساب الخبير: {account.Name}.");
            Link("My profile","ملفّي","/Experts/Profile");return reply;
        }
        if(topic is ("next" or "count" or "slots" or "sessions_range") && HasDatedDay(cleaned) && DateIn(cleaned,now) is null)
        {
            reply.Kind="clarification";reply.Message=T("That date isn't valid. Which day and month did you mean؟","هاد التاريخ مش صحيح. أي يوم وشهر قصدك؟");return reply;
        }
        if(topic=="record")
        {
            var match=Regex.Match(cleaned,RefPattern,RegexOptions.IgnoreCase);
            if(!match.Success)
                match=request.PreviousQuestions.Reverse().Select(q=>Regex.Match(Clean(q),RefPattern,RegexOptions.IgnoreCase)).FirstOrDefault(m=>m.Success)??match;
            if(!int.TryParse(string.Concat(match.Groups["id"].Value.Select(c=>(char)('0'+CharUnicodeInfo.GetDecimalDigitValue(c)))),out var id))
                return Unknown(ar);
            var row=await sessions.Where(s=>s.Id==id).Select(s=>new{s.Id,s.Topic,s.SessionDate,s.SessionTime,s.Mode,s.Status,s.PaymentStatus,s.PayBy,s.TotalFee,s.BaseFee,s.ServiceFee,s.ExpertCommission}).SingleOrDefaultAsync(ct);
            if(row is null){reply.Message=T("I couldn't find that session in your expert account.","ما لقيت هالجلسة بحسابك كخبير.");return reply;}
            var status=State(row.Status,row.PaymentStatus,row.PayBy);
            reply.Message=T($"Session S-{id}: {status}.",$"الجلسة S-{id}: {status}.");
            if(row.Status=="approved" && (row.PayBy==null||row.PayBy>utc)) reply.Message+=T(" Approval and payment are separate; the client pays next."," بعد الموافقة، الخطوة الجاية الدفع من العميل.");
            var card=new AssistantCard(row.Topic,When(row.SessionDate,row.SessionTime)+" · "+Mode(row.Mode),status,SessionLink(id));
            if(AssistantRecordFollowup.IsSharePercentage(request.Prompt) || Has(cleaned,@"دفع|نسب|عمول|حص[هةت]|نصيبي|ربح|اخذ|paid|fee|price|earn|share|commission|percent"))
            {
                var item=(await payouts.ReadExpertReportEarningsAsync(account.Id,[id],utc,ct)).SingleOrDefault();
                var facts=new List<AssistantFact>{new(T("Base price","سعر الجلسة الأساسي"),Money(row.BaseFee)),
                    new(T("Separate client fee","رسوم العميل المنفصلة"),Money(row.ServiceFee)),
                    new(T("Platform commission","عمولة المنصة"),Money(row.ExpertCommission)),
                    new(T("Final booked total","إجمالي الحجز المسجّل"),Money(row.TotalFee))};
                if(item is not null) facts.Add(new(T("Your recorded share","حصتك المسجّلة"),Money(item.Net)));
                if(item is not null && row.BaseFee > 0 && AssistantRecordFollowup.MentionsPercentage(request.Prompt))
                    facts.Add(new(T("Share of the recorded base price","نسبتك من السعر الأساسي المسجّل"),Percent(item.Net * 100m / row.BaseFee)));
                card=card with {Facts=facts};
            }
            reply.Cards.Add(card); return reply;
        }
        if(topic=="rate")
        {
            var commission=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_commission",10m,ct);
            var fee=await ConsultationWorkflowService.ReadRateAsync(db,"consultation_user_fee",6m,ct);
            reply.Source=T("Current NEXUS consultation pricing rules","إعدادات تسعير الجلسات الحالية في NEXUS");
            var retained = Math.Max(0m, 100m - commission);
            reply.Message=T($"You keep {Percent(retained)} of the base price before discounts. NEXUS deducts {Percent(commission)} from the base, and the client pays a separate {Percent(fee)} fee. Your current base rate is {Money(expert.HourlyRate)} per hour.",
                $"بصفّيلك {Percent(retained)} من السعر الأساسي قبل الخصومات. NEXUS بخصم {Percent(commission)} من السعر الأساسي، والعميل بدفع رسوم {Percent(fee)} منفصلة. سعر ساعتك الأساسي {Money(expert.HourlyRate)}.");
            var estimate=Math.Max(0m,expert.HourlyRate-Math.Round(expert.HourlyRate*commission/100m,2));
            reply.Cards.Add(new(T("New session at the current rate","جلسة جديدة بسعرك الحالي"),
                T("Before discounts. Existing sessions keep their recorded charges.","قبل الخصومات. الجلسات القديمة بتضل على أرقامها المسجّلة."),null,null)
                {Facts=[new(T("Client total","إجمالي العميل"),Money(expert.HourlyRate+Math.Round(expert.HourlyRate*fee/100m,2))),
                    new(T("Your share","حصتك"),Money(estimate))]});
            return reply;
        }
        if(topic=="earnings")
        {
            var totals=await payouts.GetMineAsync(account.Id,"expert",ct);
            reply.Message=T($"Available to request: {Money(totals.Available)}. Upcoming share (not withdrawable yet): {Money(totals.Upcoming)}.",
                $"المتاح تطلب سحبه: {Money(totals.Available)}. وحصتك القادمة اللي لسا ما بتقدر تسحبها: {Money(totals.Upcoming)}.");
            if(Has(cleaned,@"اسبوع|شهر|ايام|اليوم|امبارح|امس|week|month|days|today|yesterday"))
            {
                var period=AdminRevenueAssistant.Period(request.Prompt,now.Date);
                var completed=totals.Items.Where(i=>i.Status=="completed" && DateOnly.TryParseExact(i.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d) &&
                    d>=DateOnly.FromDateTime(period.From) && d<=DateOnly.FromDateTime(period.Through)).Sum(i=>i.Net);
                reply.Cards.Add(new(T("Completed earnings for that period","أرباح الجلسات المكتملة بهاي الفترة"),$"{period.From:yyyy-MM-dd} — {period.Through:yyyy-MM-dd}",Money(completed),null)); reply.Message=T($"Completed session earnings in {period.From:yyyy-MM-dd} to {period.Through:yyyy-MM-dd}: {Money(completed)}. Available for withdrawal overall: {Money(totals.Available)}.",$"صافي أرباح جلساتك المكتملة من {period.From:yyyy-MM-dd} إلى {period.Through:yyyy-MM-dd}: {Money(completed)}. إجمالي المتاح للسحب: {Money(totals.Available)}.");
            }
            Link("Earnings wallet","محفظة الأرباح","/Experts/Wallet"); return reply;
        }
        if(topic=="review")
        {
            var review=await ExpertReviewQuery.Eligible(db,expert.Id,now).AsNoTracking().GroupBy(_=>1)
                .Select(g=>new{Count=g.Count(),Average=g.Average(r=>(decimal)r.Rating)}).SingleOrDefaultAsync(ct);
            reply.Message=review is null?T("No eligible session reviews yet.","لسّا ما في تقييمات مؤهلة لجلساتك.")
                :T($"You have {review.Count} reviews, averaging {review.Average:0.0} out of 5.",$"عندك {review.Count} تقييم، بمتوسط {review.Average:0.0} من 5.");
            Link("Reviews","التقييمات","/Experts/Feedback");return reply;
        }
        if(topic=="visibility")
        {
            var visible=await new ExpertDirectoryService(db).VisibleProfiles().AnyAsync(e=>e.Id==expert.Id,ct);
            reply.Message=visible?T("Your approved profile is visible in the expert directory. Clients can only book eligible times from your calendar.",
                "ملفك منشور بدليل الخبراء. الحجز إله أوقات مؤهّلة من تقويمك، فظهور الملف مش دليل إن كل الأوقات فاضية.")
                :T("Your profile is not currently returned by the public directory.","ملفك مش ظاهر حاليًا بدليل الخبراء العام.");
            Link("My profile","ملفّي","/Experts/Profile");return reply;
        }
        if(topic is "calendar" or "slots")
        {
            var periods=await (from a in db.ExpertAvailability.AsNoTracking() where a.ExpertId==expert.Id && (a.SpecificDate==null || a.SpecificDate>=today)
                join s in db.Spaces.AsNoTracking() on a.SpaceId equals s.Id into places from s in places.DefaultIfEmpty()
                orderby a.Weekday,a.StartTime select new {a.Weekday,a.SpecificDate,a.StartTime,a.EndTime,a.Mode,a.SpaceId,Space=s==null?null:s.Name}).ToListAsync(ct);
            Link("Calendar","التقويم","/Experts/Calendar");
            if(topic=="calendar")
            {
                var arDays=new[]{"الأحد","الاثنين","الثلاثاء","الأربعاء","الخميس","الجمعة","السبت"};
                reply.Message=periods.Count==0?T("No weekly availability saved yet.","لسّا ما عندك أوقات أسبوعية مسجّلة.")
                    :T($"You have {periods.Count(p=>p.SpecificDate==null)} recurring periods and {periods.Count(p=>p.SpecificDate!=null)} date-specific periods.",
                        $"عندك {periods.Count(p=>p.SpecificDate==null)} فترة أسبوعية متكررة و{periods.Count(p=>p.SpecificDate!=null)} فترة بتاريخ محدد.");
                if(periods.Count>0) reply.Cards.Add(new(T("Saved calendar (Amman)","الجدول المسجّل بتوقيت عمّان"),
                    periods.Count>8?T("Showing the first eight periods.","بعرض أول ثماني فترات."):"",null,null)
                    {Facts=periods.Take(8).Select(p=>new AssistantFact(p.SpecificDate.HasValue?p.SpecificDate.Value.ToString("yyyy-MM-dd"):(ar?arDays[p.Weekday]:((DayOfWeek)p.Weekday).ToString()),
                    $"{p.StartTime:HH:mm}–{p.EndTime:HH:mm} · {Mode(p.Mode)}"+(p.Space is null?"":" · "+p.Space))).ToList()});
                return reply;
            }
            var date=DateIn(cleaned,now)??today;
            var weekSlots=Has(cleaned,@"هالاسبوع|هاذ الاسبوع|هذا الاسبوع|الاسبوع الحالي|(?:ال|ل|لل)?اسبوع الجاي|(?:ال|ل|لل)?اسبوع القادم|(?:ال|ل|لل)?اسبوع المقبل|الاسبوع الماضي|الاسبوع اللي راح|الاسبوع الي راح|this week|next week|last week|current week");
            DateOnly? lastDay=null;
            if(weekSlots)
            {
                date=today.AddDays(-(int)today.DayOfWeek);
                if(Has(cleaned,@"الجاي|القادم|المقبل|next week")) date=date.AddDays(7);
                if(Has(cleaned,@"الماضي|اللي راح|الي راح|last week")) date=date.AddDays(-7);
                lastDay=date.AddDays(6);
                if(lastDay.Value<today){reply.Message=T("Past dates are not bookable.","المواعيد الماضية ما بتقبل الحجز.");return reply;}
                if(date<today)date=today;
            }
            var window=(await WorkspaceBookingRules.RatesAsync(db,ct)).AdvanceDays;
            if(date<today || date>today.AddDays(window)){reply.Message=T("That date is outside the current booking window.","هالتاريخ خارج فترة الحجز المتاحة حاليًا.");return reply;}
            var days=lastDay.HasValue?Math.Min(lastDay.Value.DayNumber-date.DayNumber+1,today.AddDays(window).DayNumber-date.DayNumber+1):DateIn(cleaned,now).HasValue?1:Math.Min(7,window+1);
            var directory=new ExpertDirectoryService(db);
            var rows=new List<(DateOnly Date,TimeOnly Time,string Where)>();
            var onlyOnline=Has(cleaned,@"اونلاين|online");
            var onlySpace=Has(cleaned,@"حضوري|in.person|onsite");
            if(!onlySpace) rows.AddRange((await directory.GetSlotsAsync(expert.Id,date,days,"online",null,false,ct)).Select(s=>(s.Date,s.Time,Mode("online"))));
            if(!onlyOnline)
            {
                var sites=periods.Where(p=>p.Mode=="space"&&p.SpaceId.HasValue).DistinctBy(p=>p.SpaceId).ToList();
                var named=sites.Where(p=>!string.IsNullOrWhiteSpace(p.Space)&&cleaned.Contains(Clean(p.Space))).ToList();
                foreach(var site in named.Count>0?named:sites)
                    rows.AddRange((await directory.GetSlotsAsync(expert.Id,date,days,"space",site.SpaceId,false,ct))
                        .Select(s=>(s.Date,s.Time,site.Space??Mode("space"))));
            }
            var range=days==1?$"{date:yyyy-MM-dd}":$"{date:yyyy-MM-dd} — {date.AddDays(days-1):yyyy-MM-dd}";
            reply.Message=rows.Count==0?T($"No bookable times were found for {range}.",$"ما في أوقات متاحة للحجز بالفترة {range}.")
                :T($"I found {rows.Count} bookable times for {range}.",$"لقيت {rows.Count} موعد متاح للحجز بالفترة {range}.");
            if(rows.Count>0) reply.Cards.Add(new(T("Bookable slots (Amman)","المواعيد المتاحة بتوقيت عمّان"),
                rows.Count>8?T("Showing the first eight options.","بعرض أول ثمانية خيارات."):"",null,null)
                {Facts=rows.OrderBy(s=>s.Date).ThenBy(s=>s.Time).Take(8).Select(s=>new AssistantFact(When(s.Date,s.Time),s.Where)).ToList()});
            return reply;
        }
        if(topic=="sessions_range")
        {
            var week = Has(cleaned,@"هالاسبوع|هاذ الاسبوع|هذا الاسبوع|الاسبوع الحالي|(?:ال|ل|لل)?اسبوع الجاي|(?:ال|ل|لل)?اسبوع القادم|(?:ال|ل|لل)?اسبوع المقبل|الاسبوع الماضي|الاسبوع اللي راح|الاسبوع الي راح|this week|next week|last week|current week");
            var selectedDay = DateIn(cleaned, now);
            DateOnly start, end;
            if(week)
            {
                start=today.AddDays(-(int)today.DayOfWeek);
                if(Has(cleaned,@"الجاي|القادم|المقبل|next week")) start=start.AddDays(7);
                if(Has(cleaned,@"الماضي|اللي راح|الي راح|last week")) start=start.AddDays(-7);
                end=start.AddDays(6);
            }
            else if(selectedDay.HasValue){start=end=selectedDay.Value;}
            else { var all = Has(cleaned,@"كل الجلسات|كل جلساتي|كل الحجوزات|كل حجوزاتي|all sessions|all bookings") || (Has(cleaned,@"حجوزاتي|الحجوزات اللي عندي|حجوزات عندي|my bookings|show bookings|list bookings") && !Has(cleaned,@"القادم|الجاي|المقبل|upcoming|next")); start=all?DateOnly.MinValue:today;end=DateOnly.MaxValue; }
            var range=sessions.Where(s=>s.SessionDate>=start && s.SessionDate<=end);
            if(Has(cleaned,@"طلبات|قيد الموافقه|بانتظار الموافقه|pending|requests?")) range=range.Where(s=>s.Status=="requested");
            else if(Has(cleaned,@"بانتظار الدفع|awaiting payment|unpaid")) range=range.Where(s=>s.Status=="approved"&&(s.PaymentStatus=="unpaid"||s.PaymentStatus=="invoiced"));
            var total=await range.CountAsync(ct);
            var items=await (start==DateOnly.MinValue ? range.OrderByDescending(s=>s.SessionDate).ThenByDescending(s=>s.SessionTime).ThenByDescending(s=>s.Id) : range.OrderBy(s=>s.SessionDate).ThenBy(s=>s.SessionTime).ThenBy(s=>s.Id))
                .Take(8).Select(s=>new{s.Id,s.Topic,s.SessionDate,s.SessionTime,s.Mode,s.Status,s.PaymentStatus,s.PayBy}).ToListAsync(ct);
            var label=start==DateOnly.MinValue?T("all dates","كل التواريخ"):end==DateOnly.MaxValue?T($"from {start:yyyy-MM-dd}", $"من {start:yyyy-MM-dd}"):start==end?$"{start:yyyy-MM-dd}":$"{start:yyyy-MM-dd} - {end:yyyy-MM-dd}";
            reply.Message=T($"You have {total} recorded session(s) for {label} (Amman time).",$"عندك {total} جلسة مسجلة للفترة {label} (بتوقيت عمّان).");
            if(total>8)reply.Message+=T(" Showing the first eight; open your sessions for the rest."," هاي أول ٨ جلسات؛ باقي الجلسات بتلاقيها بصفحة جلساتي.");
            foreach(var item in items){
                var status=State(item.Status,item.PaymentStatus,item.PayBy);
                var payment=item.PaymentStatus switch {"paid"=>T("Paid","مدفوع"),"unpaid"=>T("Unpaid","غير مدفوع"),"invoiced"=>T("Invoiced, not paid","فاتورة، غير مدفوعة"),"refunded"=>T("Refunded","مسترد"),_=>item.PaymentStatus};
                reply.Cards.Add(new($"S-{item.Id} · {item.Topic}",When(item.SessionDate,item.SessionTime)+" · "+Mode(item.Mode),status,SessionLink(item.Id)){Facts=[new(T("Payment","الدفع"),payment)]});
            }
            Link("All sessions","كل الجلسات","/Experts/Meetings?tab=all");
            return reply;
        }

        if(topic=="count")
        {
            var q=sessions;
            var date=DateIn(cleaned,now);
            var hasRange=Has(cleaned,@"اسبوع|شهر|ايام|week|month|days?");
            if(date.HasValue) q=q.Where(s=>s.SessionDate==date);
            else if(hasRange)
            {
                var period=AdminRevenueAssistant.Period(request.Prompt,now.Date);
                var start=DateOnly.FromDateTime(period.From);var end=DateOnly.FromDateTime(period.Through);
                q=q.Where(s=>s.SessionDate>=start&&s.SessionDate<=end);
            }
            else if(Has(cleaned,@"الجاي|القادم|upcoming")) q=future;
            if (request.CountDates)
            {
                await AssistantBookingCounts.AddDatesAsync(reply, q.Where(s => s.Status=="requested" ||
                        s.PaymentStatus=="paid" && (s.Status=="confirmed" || s.Status=="completed"))
                    .Select(s=>new AssistantBookingCounts.Item { Id=s.Id, Session=true, Date=s.SessionDate, Time=s.SessionTime, Status=s.Status, Payment=s.PaymentStatus }),
                    account.Role, ar, ct);
                return reply;
            }
            var stats=await q.GroupBy(_=>1).Select(g=>new{Paid=g.Count(s=>s.PaymentStatus=="paid"&&(s.Status=="confirmed"||s.Status=="completed")),
                Requested=g.Count(s=>s.Status=="requested"),Completed=g.Count(s=>s.Status=="completed"&&s.PaymentStatus=="paid")}).SingleOrDefaultAsync(ct);
            reply.Message=T($"By session date: {stats?.Paid??0} paid, including {stats?.Completed??0} completed. {stats?.Requested??0} still show as requested.",
                $"حسب تاريخ الجلسة: {stats?.Paid??0} مدفوعة، منهم {stats?.Completed??0} مكتملة، و{stats?.Requested??0} بحالة طلب.");
            Link("Sessions","الجلسات","/Experts/Meetings");return reply;
        }
        if(topic is not ("summary" or "next" or "requests" or "waiting")) return Unknown(ar);
        var day=topic is "next" or "requests" or "waiting" ? DateIn(cleaned,now):null;
        var scheduled=topic=="requests"?pending:topic=="waiting"?waiting:ready;
        if(day.HasValue)
        {
            scheduled=topic=="next"
                ? sessions.Where(s=>s.SessionDate==day && s.Status!="cancelled" && s.Status!="declined" && s.Status!="expired")
                : scheduled.Where(s=>s.SessionDate==day);
        }
        if(topic=="summary")
        {
            var todayCount=await ready.CountAsync(s=>s.SessionDate==today,ct);
            var pendingCount=await pending.CountAsync(ct); var waitingCount=await waiting.CountAsync(ct);
            reply.Message=T($"Today: {todayCount} paid upcoming sessions. {pendingCount} requests need review and {waitingCount} are waiting for payment.",
                $"اليوم عندك {todayCount} جلسة مدفوعة جاية. وفي {pendingCount} طلب بده مراجعتك و{waitingCount} بانتظار الدفع.");
        }
        else
        {
            var n=await scheduled.CountAsync(ct);
            reply.Message=topic=="requests"?T($"{n} session requests need your review.",$"في {n} طلب جلسة بدّه مراجعتك.")
                :topic=="waiting"?T($"{n} approved sessions await client payment.",$"في {n} جلسة موافق عليها وبانتظار دفع العميل.")
                :day.HasValue ? n==0
                    ? T($"No sessions are recorded for {day:yyyy-MM-dd}.",$"ما عندك جلسات مسجّلة بتاريخ {day:yyyy-MM-dd}.")
                    : T($"You have {n} session(s) on {day:yyyy-MM-dd}. The saved times and statuses are below.",$"عندك {n} جلسة بتاريخ {day:yyyy-MM-dd}. هاي أوقاتها وحالتها:")
                :n==0?T("No upcoming paid sessions for that view.","ما في جلسات مدفوعة جاية بهالفترة.")
                :T($"{n} paid upcoming sessions. Here are the nearest ones.",$"عندك {n} جلسة مدفوعة جاية. هاي أقرب المواعيد:");
        }
        if (day.HasValue && topic is ("requests" or "waiting")) reply.Message += T($" Date: {day:yyyy-MM-dd}.", $" التاريخ: {day:yyyy-MM-dd}.");
        var cards=await scheduled.OrderBy(s=>s.SessionDate).ThenBy(s=>s.SessionTime).ThenBy(s=>s.Id)
            .Take(topic=="next"&&day is null?1:4).Select(s=>new{s.Id,s.Topic,s.SessionDate,s.SessionTime,s.Mode,s.Status,s.PaymentStatus,s.PayBy}).ToListAsync(ct);
        if (topic == "next" && cards.Count == 1)
        {
            var nextSession = cards[0];
            reply.Message = T($"Session S-{nextSession.Id} is on {When(nextSession.SessionDate,nextSession.SessionTime)} (Amman time), {Mode(nextSession.Mode)}.",
                $"الجلسة S-{nextSession.Id} موعدها {When(nextSession.SessionDate,nextSession.SessionTime)} بتوقيت عمّان، {Mode(nextSession.Mode)}.");
        }
        foreach(var s in cards) reply.Cards.Add(new("S-"+s.Id+" · "+s.Topic,When(s.SessionDate,s.SessionTime)+" · "+Mode(s.Mode),
            State(s.Status,s.PaymentStatus,s.PayBy),SessionLink(s.Id)));
        Link("Session requests","طلبات الجلسات",topic=="requests"?"/Experts/Meetings?tab=requests":"/Experts/Meetings?tab=upcoming");
        return reply;
    }

    internal static AssistantReply ProjectGuide(string key,bool ar)
    {
        string T(string en,string arabic)=>ar?arabic:en;
        return key switch {
            "expert_availability"=>Guide(T("Open Calendar → Add availability. Choose days, start/end and Online or In person. For In person pick a workspace and keep the entire period within its opening hours. Save to publish those periods.","من Calendar اضغط Add availability. حدّد الأيام والوقت واختر أونلاين أو حضوري. للحضوري اختار مساحة وخلي كامل الفترة ضمن أوقات دوامها، وبعدين احفظ."),"/Experts/Calendar"),
            "expert_requests" or "booking"=>Guide(T("Open Session requests and choose the session. Review the details before accepting or declining. Approval asks the client to pay; it doesn't mark the session paid.","من طلبات الجلسات افتح الجلسة وراجع التفاصيل قبل ما توافق أو ترفض. الموافقة بتطلب الدفع من العميل؛ ما بتسجّل الجلسة مدفوعة."),"/Experts/Meetings?tab=requests"),
            "expert_payout" or "payments"=>Guide(T("In Earnings wallet, check the available amount. If eligible, review and confirm a payout request there. Upcoming sessions are not withdrawable yet.","من محفظة الأرباح شوف الرصيد المتاح. إذا متاح سحب، راجع طلب السحب وأكّده من الصفحة. أرباح الجلسات القادمة لسا ما بتنسحب."),"/Experts/Wallet"),
            "expert_report"=>Guide(T("In Reports, choose 7, 30 or 90 days by payment date. Filter by Online or In person; Download Excel saves the currently selected report.","من Reports اختار 7 أو 30 أو 90 يوم حسب تاريخ الدفع. بتقدر تفلتر أونلاين أو حضوري، وتنزّل Excel لنفس الفلتر."),"/Experts/Reports"),
            "cancellation" or "session" or "notifications" or "profile" or "contact" or "security"=>PlatformGuide.Answer(key,"expert",ar),
            _=>Unknown(ar)
        };
        AssistantReply Guide(string message,string link)=>new(){Intent="expert_guidance",Kind="guidance",Message=message,
            Source=T("NEXUS expert portal workflow","خطوات مثبتة من بوابة الخبير"),Actions=[new(T("Open page","فتح الصفحة"),link)]};
    }

    internal static AssistantReply Unknown(bool ar)=>new(){Intent="help",Kind="clarification",Source="",
        Message=ar?"ما عندي جواب مؤكّد لهالسؤال من بيانات NEXUS أو قواعد المشروع. إذا قصدك جلسة معيّنة احكيلي رقمها.":"I don't have a verified answer from NEXUS records or project rules. If you mean a specific session, include its reference.",
        Suggestions=ar?["متى أقرب جلسة عندي؟","شو الطلبات اللي بدها موافقتي؟","قديش المتاح للسحب؟"]:["When is my next session?","What requests need review?","How much is available to withdraw?"]};
}


