using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

public sealed record CompanyRoomDraft(string? City, int? People, DateOnly? Day, bool Week, string Missing, bool Cheapest=false);
internal static partial class CompanyChat
{
    internal const string Menu = "company_help_menu";
    internal const string Work = "company_work";
    internal const string Pay = "company_due";
    internal const string Spend = "company_cash";
    internal const string Change = "company_change_booking";
    internal const string Room = "company_room_picker";
    internal const string Guide = "company_help_booking";
    private static string Clean(string text) => PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text))
        .Replace('ة','ه').Replace('ى','ي').Trim(' ', '.', ',', '،', '?', '!', '؟');
    private static bool Has(string q,string pattern) => Regex.IsMatch(q,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static string Money(decimal n) => n.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";

    private static bool InvoiceTotalFollowup(string q) => Has(q,@"^(?:و|طيب\s+)?(?:(?:قديش|قدش|اديش|كم|شو|ايش|how much)\s+)?(?:مجموعهم|اجماليهم|المجموع|الاجمالي|their total|total of them|total combined)$");
    internal static string? Match(string text, AssistantConversation.State? prior)
    {
        var q = Clean(text);
        var insight=InsightsIntent(q,prior);
        if(insight==Private) return Private;
        if(Has(q,@"^(?:(?:\u0634\u0648|\u0627\u064a\u0634|\u0643\u0645|\u0627\u0639\u0631\u0636|\u0648\u0631\u062c\u064a\u0646\u064a|\u062c\u064a\u0628\u0644\u064a|\u0641\u0631\u062c\u064a\u0646\u064a)\s+(?:\u0647\u064a\s+|\u0641\u064a\s+)?)?(?:\u062d\u062c\u0648\u0632\u0627\u062a|\u062d\u062c\u0648\u0627\u0632\u062a|\u062d\u062c\u0632|\u0645\u0648\u0627\u0639\u064a\u062f)\s+(?:\u0627\u0644\u0641\u0631\u064a\u0642|\u0641\u0631\u064a\u0642\u064a|\u0641\u0631\u064a\u0642\u0646\u0627|\u0627\u0644\u0634\u0631\u0643\u0647|\u0634\u0631\u0643\u062a\u064a|\u0634\u0631\u0643\u062a\u0646\u0627|\u0627\u0644\u062a\u064a\u0645)(?:\s+(?:\u0627\u0644\u062c\u0627\u064a\u0647|\u0627\u0644\u0642\u0627\u062f\u0645\u0647|\u0627\u0644\u062d\u0627\u0644\u064a\u0647|\u0627\u0644\u064a\u0648\u0645|\u0628\u0643\u0631\u0627))?$")) return Work;
        if (AssistantRecordFollowup.BuyerReference("company", text) is not null) return VerifiedReferenceRequest(text)?null:Unknown;
        if(prior?.Intent==Invoices&&InvoiceTotalFollowup(q))return Invoices;
        if (prior?.Intent is (Invoices or Pay) && Has(q,@"^(?:و|طيب\s*)?(?:قديش|قدش|اديش|كم|شو|ايش|how much)\s*(?:المبلغ المطلوب|المبلغ المستحق|المبلغ|علينا|المجموع|الاجمالي|total|do we owe|is due)?$")) return Pay;
        if(insight is not null) return insight;
        if (Has(q,@"حساب شركه ثاني|حجوزات شركه ثاني|رصيد شركه ثاني|another compan|other compan|credit card number|باسورد|كلمه السر")) return null;
        if (Has(q,@"\bcompany assistant\b|\bhow can you help (?:my|our) company\b|\bwhat can (?:you|nexus) do for (?:my|our) company\b|مساعد الشركه|شو.{0,16}(?:بتساعد|بتقدم|بقدر اعمل|بتقدر تساعد).{0,16}(?:الشركه|شركتي|الفريق)|شو بتقدر تساعدني|شو بتقدم هاي المنصه")) return Menu;
        if (prior?.Intent == Menu)
        {
            if (q is "الاول" or "الاولي" or "1" or "١" or "first") return Work;
            if (q is "الثاني" or "الثانيه" or "2" or "٢" or "second") return Pay;
            if (q is "الثالث" or "الثالثه" or "3" or "٣" or "third") return Spend;
            if (q is "الرابع" or "الرابعه" or "4" or "٤" or "fourth") return Room;
        }
        if (Has(q,@"كم.{0,12}(?:صرفنا|دفعنا)|مصروف(?:نا|ات الشركه)|مدفوعات الشركه|قديش.{0,12}(?:صرفنا|دفعنا)|(?:our|company|team)\s+(?:spending|expenses)|how much (?:have|did) we (?:spend|pay)|monthly spending") ||
            prior?.Intent == Spend && Has(q,@"^(?:و|طيب\s*)?(?:قديش|كم|شو)?\s*(?:للخبراء|للجلسات|للمساحات|للغرف|تفصيل|breakdown|experts|spaces|sessions)$")) return Spend;
        if (Has(q,@"بده دفع|بدها دفع|يحتاج دفع|تحتاج دفع|لازم ندفع|ضال.{0,9}دفع|دفعات علينا|فواتير علينا|غير مدفوع|دفعات مستحقه|دفعات مستحقه للشركه|المبلغ المطلوب|المبلغ المستحق|كم علينا|قديش علينا|\b(?:payments due|awaiting payment|unpaid invoices|what (?:do we|needs to) pay|outstanding payments)\b")) return Pay;
        if (Has(q,@"\b(?:how (?:do|can) we book|company booking process|how to book for our team)\b|كيف.{0,12}(?:احجز|نحجز|الحجز).{0,14}(?:للشركه|للفريق|تيم)")) return Guide;
        if (Has(q,@"حجوزات الفريق|حجوزات الشركه|احجزنا|حجوزاتنا|الحجز الجاي للشركه|شو عنا.{0,12}(?:حجز|مواعيد)|مين مستني موافقه|شو.{0,14}(?:بانتظار|بده|بدها).{0,10}موافقه|\b(?:team bookings|company bookings|next team booking|upcoming team bookings|team reservations|pending approval|awaiting approval)\b") &&
            !Has(q,@"نحجز|احجزلي|ابحث|find us|look for")) return Work;

        if (Has(q,@"(?:اغير|غير|تغيير|اعدل|تعديل|اجل|تاجيل|\breschedule\b|\bchange\b).{0,24}(?:حجز|موعد|\bbookings?\b|\breservations?\b)") && !Has(q,@"مسود[هة]")) return Change;
        if (RoomDate(text).HasValue && Has(q,@"(?:عنا|عندي|النا|في لنا|في عنا)\s+(?:اي\s+)?(?:حجز|حجوزات)|\bdo we have (?:a |any )?(?:booking|reservation)")) return Work;
        if (Has(q,@"(?:بتقدر(?:ي|وا)?|م?مكن|فيك(?:ي)?|بدنا|بدي)\s+(?:تحجز(?:لي|لنا)?|نحجز|احجز|(?:اعمل|نعمل|اسوي|نسوي)\s+حجز|حجز(?=\s|$))|احجز(?:لي|لنا)|\b(?:can|could|would) you (?:book|reserve)\b|\b(?:book|reserve) (?:us|me)\b|\b(?:make|start) (?:a )?new (?:booking|reservation)\b") &&
            !Has(q,@"الغاء|الغي|تعديل|تاجيل|cancel|reschedule|خبير|استشاره|جلسه|consultation|expert")) return Room;

        var existingBooking = Has(q,@"(?:^|\s)(?:حجز(?:ي|نا|ات(?:ي|نا)?)?|الحجز|الحجوزات|موعد(?:ي|نا)?|الموعد|جلس(?:ه|تنا)|الجلسه)(?=\s|$)|\b(?:our|team|company|next|last|latest)\b.{0,25}\b(?:bookings?|reservations?|sessions?)\b");
        var asksWhen = Has(q,@"متي|امتي|ايمتي|اي وقت|اي يوم|اي ساعه|اي تاريخ|\bwhen\b|\bwhat (?:date|day|time)\b");
        var existingAction = !Has(q,@"كيف|بدي|بدنا|نقدر|اقدر|احجزلي|نحجز|الغاء|الغي|تاجيل|تعديل|\b(?:can we|how (?:do|can)|find|look for|cancel|reschedule)\b");
        if (existingBooking && existingAction &&
            (asksWhen || IsLatest(q) || WantsNext(q))) return Work;

        if (prior?.CompanyRoom is { } draft)
        {
            var next = MemberCostJourney.FindCity(text) is not null || RoomDate(text).HasValue ||
                MemberPlanChat.People(text).HasValue || IsWeek(q) || draft.Missing=="people" && BarePeople(q).HasValue;
            if (next && !Has(q,@"حجوزات|حجزنا|فاتوره|دفعنا|report|wallet|invoice")) return Room;
        }
        if (Has(q,@"غرف|meeting room|workspace for|room for") &&
            Has(q,@"بدي|بدنا|بحاجه|في|دور|احجز|لفريقي|للفريق|للشركه|فريق|need|find|look|available|for our|our team|company room")) return Room;
        return null;
    }

    private static bool IsLatest(string q)=>Has(q,@"(?:اخر|السابق|الماضي).{0,30}(?:حجز|موعد|جلس)|(?:حجز|موعد|جلس).{0,30}(?:الاخير|السابق|الماضي)|\b(?:last|latest|most recent)\b.{0,20}\b(?:booking|reservation|session)\b");
    private static bool WantsNext(string q)=>Has(q,@"(?:اقرب|الجاي|القادم).{0,20}(?:حجز|موعد|جلس)|(?:حجز|موعد|جلس).{0,20}(?:الجاي|القادم)|\b(?:next|upcoming)\b.{0,22}\b(?:bookings?|reservations?|sessions?)\b");
    private static bool StartsOver(string q)=>Has(q,@"حجز\s+(?:جديد|ثاني)|\b(?:a |another )?new (?:booking|reservation)\b");

    private static bool IsWeek(string q)=>Has(q,@"الاسبوع\s+(?:الجاي|القادم)|\bnext week\b");
    private static DateOnly? RoomDate(string prompt)
    {
        var date=MemberPlanChat.MentionedDate(prompt);
        if(date.HasValue) return date;
        var q=Regex.Replace(Clean(prompt),@"[\u0660-\u0669\u06f0-\u06f9]",
            m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
        var relative=Regex.Match(q,@"(?<!\d)(?<day>\d{1,2})(?:st|nd|rd|th)?\s*(?:(?:من\s+)?(?:هالشهر|(?:ه(?:ذا|اد)\s+)?الشهر)(?:\s+(?<next>الجاي|القادم|المقبل))?|of\s+(?<next>next)\s+month|of\s+this\s+month)(?!\p{L})");
        if(!relative.Success)
            relative=Regex.Match(q,@"(?:^|\s)(?:يوم|بتاريخ|تاريخ)\s+(?<day>\d{1,2})(?![\d:/-])|^(?<day>\d{1,2})\s+الشهر$");
        if(!relative.Success) return null;
        var month=DateOnly.FromDateTime(BookingTime.JordanNow).AddMonths(relative.Groups["next"].Success?1:0);
        var day=int.Parse(relative.Groups["day"].Value,CultureInfo.InvariantCulture);
        return day>=1 && day<=DateTime.DaysInMonth(month.Year,month.Month)?new(month.Year,month.Month,day):DateOnly.MinValue;
    }

    private static int? BarePeople(string q)
    {
        q=Regex.Replace(q,@"[\u0660-\u0669\u06f0-\u06f9]",m=>CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]).ToString(CultureInfo.InvariantCulture));
        return int.TryParse(q,out var n)&&n is >=1 and <=100?n:null;
    }

    internal static async Task<(AssistantReply Reply, CompanyRoomDraft? Draft)> RunAsync(NexusDbContext db, User account, string stamp,
        AssistantRequest request,string intent,AssistantConversation.State? prior,CancellationToken ct)
    {
        if (account.Role != "company" || account.CompanyId is not int id) throw new UnauthorizedAccessException();
        var own = db.Companies.AsNoTracking().Where(c=>c.Id==id && c.Status=="approved" &&
            db.Users.Any(u=>u.Id==account.Id && u.CompanyId==c.Id && u.Role=="company" && u.Status=="active" && u.SecurityStamp==stamp));
        if (!await own.AnyAsync(ct)) throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en,string arabic)=>ar?arabic:en;
        var reply=new AssistantReply{Intent=intent,Kind="company_answer",Language=request.Language,
            Source=T("Your company records in NEXUS","سجلات شركتك في NEXUS")};
        var q=Clean(request.Prompt); var utc=DateTime.UtcNow; var jordan=BookingTime.JordanNow; var today=DateOnly.FromDateTime(jordan);
        if(intent==Invoices && prior?.Intent==Invoices && InvoiceTotalFollowup(q)){var previous=prior.Questions.Reverse().Select(Clean).FirstOrDefault(x=>Has(x,@"فاتور|فواتير|invoice|billing statement"));if(previous is not null)q=previous;}
        if(await TryInsightsAsync(db,own,reply,intent,q,today,utc,ct)) return (reply,null);
        if (intent == Menu)
        {
            reply.Message=T("I can check company bookings, team members, budgets, invoices and availability. What should we start with?",
                "بقدر أشيّك على حجوزاتكم، أعضاء الفريق، الميزانية والفواتير، أو أدور على غرفة. من وين نبلّش؟");
            reply.Suggestions=ar?["حجوزات الفريق","دفعات مستحقة","مصروف الشركة","دورلي على غرفة للفريق"]:
                ["Team bookings","Payments due","Company spending","Find a room for our team"];
            return (reply,null);
        }
        if(intent==Change)
        {
            reply.Message=T("I can't change an existing booking in chat. Open Team bookings to check the current booking and the options its status allows. Nothing was changed.",
                "ما بقدر أغيّر موعد حجز قائم من الشات. افتحي حجوزات الفريق وشوفي الخيارات المتاحة حسب حالة الحجز. ما تغيّر أي حجز.");
            reply.Actions=[new(T("Open team bookings","افتحي حجوزات الفريق"),"/Companies/Bookings")];
            return (reply,null);
        }
        if(intent==Guide)
        {
            reply.Message=T("From the Company account pick a room, the date and group size, then review and submit. If the space requires approval, wait for it before using the payment option. Chat does not book or charge.",
                "من حساب الشركة اختاري الغرفة والتاريخ وعدد الأشخاص، وراجعي الطلب قبل الإرسال. إذا المساحة بتطلب موافقة، استنيها قبل الدفع. الشات ما بحجز ولا بدفع عنك.");
            reply.Actions=[new(T("Open company booking","افتحي حجز الشركة"),"/Companies/Booking")];
            return (reply,null);
        }
        if(intent==Room)
        {
            reply.Source=T("Verified public workspace availability","توفر المساحات المنشور في NEXUS");
            var state=StartsOver(q)?null:prior?.CompanyRoom;
            var cheapest=WantsCheap(q)||state?.Cheapest==true;
            var city=MemberCostJourney.FindCity(request.Prompt) ?? JordanGovernorates.Find(state?.City);
            var people=MemberPlanChat.People(request.Prompt) ?? (state?.Missing=="people" ? BarePeople(q):null) ?? state?.People;
            var textDate=RoomDate(request.Prompt);
            var week=IsWeek(q) || textDate is null && state?.Week==true;
            var date=IsWeek(q)?null:textDate??state?.Day;
            (AssistantReply,CompanyRoomDraft?) Ask(string field,string en,string arabic)
            {
                reply.Kind="clarification";reply.Message=T(en,arabic);
                return (reply,new(city?.Name,people,date==DateOnly.MinValue?null:date,week,field,cheapest));
            }
            if(textDate==DateOnly.MinValue || date is { } past && past<today)
                return Ask("date","That date is invalid or has already passed. Which date should I check? You can write it as DD/MM.",
                    "التاريخ مش صالح أو مرق. شو التاريخ اللي أشيّك عليه؟ ممكن تكتبيه يوم/شهر.");
            if(city is null)
            {
                reply.Suggestions=ar?["إربد","عمّان","الزرقاء"]:["Irbid","Amman","Zarqa"];
                var dateLabel=date?.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
                if(StartsOver(q) && dateLabel is null)
                    return Ask("city","Let's look for a room for a new booking. Which city?",
                        "تمام، مندور على غرفة لحجز جديد. بأي مدينة بدّك تكون؟");
                return Ask("city",dateLabel is null?(cheapest?"Which city should I compare room prices in?":"Which city should I check for your team?"):
                    $"I can check room availability for {dateLabel}. I won't make a booking. Which city?",
                    dateLabel is null?(cheapest?"بأي مدينة أقارن أسعار الغرف المتاحة لفريقك؟":"بأي مدينة بدّك غرفة للفريق؟"):
                    $"بقدر أشيّك على غرفة للفريق بتاريخ **{dateLabel}**، بس ما بعمل الحجز عنك. بأي مدينة؟");
            }
            if(people is null)
                return Ask("people","How many people does the room need to fit?","كم شخص بالفريق؟");
            var spaces=new WorkspaceDirectoryService(db);
            var visible=spaces.Active.Where(s=>s.City==city.Name);
            var candidates=await (from Space in visible
                        join Unit in db.Units.AsNoTracking() on Space.Id equals Unit.SpaceId
                        where !Unit.IsBlocked && (Unit.UnitType=="team" || Unit.UnitType=="private")
                        select new {Space.Id,Space.Name,Unit.Capacity}).ToListAsync(ct);
            var label=MemberCostJourney.CityLabel(city,ar);
            if(candidates.Count==0)
                return Ask("city",$"I couldn't verify a published room in {label}. Which other city should I check?",
                    $"ما لقيت غرفة منشورة في {label}. بأي مدينة ثانية أشيّك؟");
            var max=candidates.Max(x=>x.Capacity);
            if(max<people)
                return Ask("people",$"The largest listed room in {label} fits {max}, not {people}. You can change the city or group size.",
                    $"أكبر غرفة منشورة في {label} بتسع {max}، مش {people}. فيكي تغيّري المدينة أو العدد إذا بناسبكم.");
            if((date is null || date==DateOnly.MinValue)&&!week)
                return Ask("date","Which date should I check for your team?","لأي يوم بدك أشيّك التوفّر؟");
            var hourly=Has(q,@"\b(?:hourly|hours?|[ap]\.?m\.?)\b|الساعه|ساعه|ساعات|\d{1,2}:\d{2}");
            if(hourly)
                return Ask("date","The chat can verify full-day availability. For specific hours, review the company booking page.",
                    "هون بقدر أشيّك على حجز اليوم الكامل. إذا بدّك ساعات محددة، شيّكي عليها بصفحة حجز الشركة.");
            if(await NEXUS_Masterpiece_Orange.Areas.Common.Services.PlatformAvailability.ReservationsPausedAsync(db,ct))
                return Ask("date","New reservations are paused; I can't verify a bookable option right now.","الحجوزات الجديدة موقوفة مؤقتًا، فما بقدر أأكد خيار للحجز هسا.");
            var window=(await WorkspaceBookingRules.RatesAsync(db,ct)).AdvanceDays;
            var from=week ? today.AddDays(7-(int)today.DayOfWeek):date!.Value;
            var end=week?from.AddDays(6):from;
            if(from<today||from>today.AddDays(window))
                return Ask("date","Choose a future date inside the booking window.","اختاري تاريخ جاي ضمن فترة الحجز المسموحة.");
            if(end>today.AddDays(window))end=today.AddDays(window);
            var shortlist=candidates.Where(x=>x.Capacity>=people).DistinctBy(x=>x.Id).OrderBy(x=>x.Id).ToArray();
            for(var check=from;check<=end;check=check.AddDays(1))
            {
                var found=new List<(decimal Price,AssistantCard Card)>();
                foreach(var candidate in shortlist)
                {
                    var suggestion=await spaces.DetailsAsync(candidate.Id,new(){Date=check,DurationType="daily"},ct);
                    var unit=suggestion?.Units.Where(u=>u.Available&&u.Type is ("team" or "private")&&u.Capacity>=people)
                        .OrderBy(u=>u.Price).FirstOrDefault();
                    if(unit is null) continue;
                    var labelDate=check.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture);
                    var url=$"/Companies/Booking?space={candidate.Id}&date={check:yyyy-MM-dd}&durationType=daily&unitId={unit.Id}&people={people}";
                    if(cheapest)
                    {
                        found.Add((unit.Price,new(candidate.Name,
                            T($"{labelDate} · {unit.Name??unit.Code} · fits {unit.Capacity} people",$"{labelDate} · {unit.Name??unit.Code} · بتسع {unit.Capacity} أشخاص"),
                            T("Base price: ","السعر الأساسي: ")+Money(unit.Price),new(T("Review company booking","راجعي حجز الشركة"),url))));
                        continue;
                    }
                    reply.Message=T("I found a full-day option for the team. I haven't held or booked it.",
                        "لقيت خيار متاح لفريقك لليوم الكامل. ما حجزته ولا ثبّتته.");
                    reply.Cards=[new(candidate.Name,T($"{labelDate} · {unit.Name??unit.Code} · fits {unit.Capacity} people",
                        $"{labelDate} · {unit.Name??unit.Code} · بتسع {unit.Capacity} أشخاص"),
                        T("Base price: ","السعر الأساسي: ")+Money(unit.Price),new(T("Review company booking","راجعي حجز الشركة"),url))];
                    return (reply,new(city.Name,people,check,false,"date"));
                }
                if(found.Count>0)
                {
                    reply.Message=T("This is the lowest available full-day base price I verified for that date. Fees and extras are not included.",
                        "هاد أقل سعر أساسي قدرت أتحقّق منه لغرفة متاحة هاليوم. السعر قبل الرسوم والإضافات.");
                    reply.Cards=[found.OrderBy(x=>x.Price).First().Card];
                    return (reply,new(city.Name,people,check,false,"date",true));
                }
            }
            return Ask("date",$"I couldn't verify a room for {people} in {label} from {from:dd/MM} to {end:dd/MM}. Try another date or city.",
                $"ما لقيت غرفة متاحة لـ{people} في {label} من {from:dd/MM} لـ{end:dd/MM}. جرّبي تاريخ أو مدينة ثانية.");
        }

        var bookings=from b in db.Bookings.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on b.SpaceId equals s.Id
            where b.Payer=="company" && own.Any(c=>c.Id==b.CompanyId)
            select new CompanyRow { Id=b.Id,Kind="spaces",Name=s.Name,Date=b.BookingDate,Start=b.StartTime,
                Status=b.Status,Payment=b.PaymentStatus,PayBy=b.PayBy,ReviewBy=b.ReviewBy,PaidAt=b.PaidAt,Total=b.TotalFee };
        var sessions=from c in db.Consultations.AsNoTracking()
            join expert in db.Experts.AsNoTracking() on c.ExpertId equals expert.Id
            join person in db.Users.AsNoTracking() on expert.UserId equals person.Id
            where c.Payer=="company" && own.Any(co=>co.Id==c.CompanyId)
            select new CompanyRow { Id=c.Id,Kind="sessions",Name=person.Name,Date=c.SessionDate,Start=c.SessionTime,
                Status=c.Status,Payment=c.PaymentStatus,PayBy=c.PayBy,ReviewBy=null,PaidAt=c.PaidAt,Total=c.TotalFee };
        var pool=bookings.Concat(sessions);
        if(intent==Spend)
        {
            var first=new DateOnly(today.Year,today.Month,1);
            if(Has(q,@"الشهر (?:الماضي|اللي فات)|last month") || prior?.Intent==Spend && prior.After.HasValue && !Has(q,@"هالشهر|هذا الشهر|this month")) 
                first=prior?.Intent==Spend && prior.After.HasValue && !Has(q,@"الشهر (?:الماضي|اللي فات)|last month")
                    ?DateOnly.FromDateTime(prior.After.Value):first.AddMonths(-1);
            var next=first.AddMonths(1);
            var begin=TimeZoneInfo.ConvertTimeToUtc(first.ToDateTime(TimeOnly.MinValue),BookingTime.Jordan);
            var end=TimeZoneInfo.ConvertTimeToUtc(next.ToDateTime(TimeOnly.MinValue),BookingTime.Jordan);
            var paid=await pool.Where(x=>x.Payment=="paid" && x.PaidAt>=begin && x.PaidAt<end)
                .GroupBy(x=>x.Kind).Select(g=>new {Kind=g.Key,Total=g.Sum(x=>x.Total),Count=g.Count()}).ToListAsync(ct);
            var room=paid.SingleOrDefault(x=>x.Kind=="spaces");var expert=paid.SingleOrDefault(x=>x.Kind=="sessions");
            reply.CursorDate=first.ToDateTime(TimeOnly.MinValue);
            var dateText=first.ToString("yyyy-MM",CultureInfo.InvariantCulture);
            reply.Message=T($"Paid company reservations in {dateText}: {Money(paid.Sum(x=>x.Total))}. This uses the payment date, not the visit date; no double-counting invoices.",
                $"إجمالي حجوزات الشركة المدفوعة في {dateText}: **{Money(paid.Sum(x=>x.Total))}**. حسب تاريخ الدفع، مش تاريخ الزيارة. الفاتورة ما بنعدّها مرتين.");
            reply.Cards=[new(T("Workspaces","المساحات"),T($"{room?.Count??0} paid bookings",$"{room?.Count??0} حجز مدفوع"),Money(room?.Total??0),null),
                new(T("Expert sessions","جلسات الخبراء"),T($"{expert?.Count??0} paid sessions",$"{expert?.Count??0} جلسة مدفوعة"),Money(expert?.Total??0),null)];
            reply.Actions=[new(T("Open company reports","افتحي تقارير الشركة"),"/Companies/Reports")];
            return (reply,null);
        }

        if(intent==Pay)
        {
            var due=pool.Where(x=>x.Status=="approved" && x.Payment=="unpaid" && x.PayBy!=null && x.PayBy>utc);
            var count=await due.CountAsync(ct);
            var sum=await due.SumAsync(x=>(decimal?)x.Total,ct)??0m;
            var openInvoices=db.CompanyInvoices.AsNoTracking().Where(i=>own.Any(c=>c.Id==i.CompanyId) && (i.Status=="issued"||i.Status=="overdue"));
            var invoices=await openInvoices.CountAsync(ct);
            var invoicesTotal=await openInvoices.SumAsync(i=>(decimal?)i.Total,ct)??0m;
            var pending=await openInvoices.CountAsync(i=>db.PaymentAttempts.Any(p=>p.InvoiceId==i.Id&&p.Status=="pending"),ct);
            reply.Message=count==0 && invoices==0?T("There are no company bookings ready for payment and no open company invoices.",
                "ما في حجوزات شركة جاهزة للدفع حاليًا، ولا فواتير مفتوحة.")
                : T($"Bookings ready for payment: {count}, {Money(sum)}. Open invoices: {invoices}, totalling {Money(invoicesTotal)}; {pending} already have a payment attempt pending review.",
                    $"الحجوزات الجاهزة للدفع: {count}، مجموعها **{Money(sum)}**. الفواتير المفتوحة: {invoices} بقيمة **{Money(invoicesTotal)}**، منها {pending} عليها محاولة دفع قيد المراجعة.");
            foreach(var row in await due.OrderBy(x=>x.PayBy).Take(4).ToListAsync(ct))
                reply.Cards.Add(Card(row, T("Payment deadline ","آخر موعد للدفع ")+LocalTime(row.PayBy!.Value)));
            if(count==0&&invoices==0) reply.Suggestions=ar?["حجوزات الفريق","مصروف الشركة"]:["Team bookings","Company spending"];
            reply.Actions=[new(T("Review team bookings","راجعي حجوزات الفريق"),"/Companies/Bookings")];
            return (reply,null);
        }

        if(intent==History)
        {
            var start=new DateOnly(today.Year,today.Month,1);
            var end=start.AddMonths(1);
            var rowsHistory=pool;
            if(Has(q,@"الشهر الماضي|الشهر اللي راح|last month")) { end=start; start=start.AddMonths(-1); rowsHistory=rowsHistory.Where(x=>x.Date>=start&&x.Date<end); }
            else if(Has(q,@"هالشهر|هذا الشهر|this month")) rowsHistory=rowsHistory.Where(x=>x.Date>=start&&x.Date<end);
            else if(Has(q,@"السابقه|القديمه|الماضيه|\bpast\b")) rowsHistory=rowsHistory.Where(x=>x.Date<=today);
            if(Has(q,@"مكتمل|completed")) rowsHistory=rowsHistory.Where(x=>x.Status=="completed");
            var recorded=await rowsHistory.CountAsync(ct);
            reply.Message=T($"**{recorded}** company bookings match. Here are up to four most recent.",
                $"في **{recorded}** حجوزات مطابقة بسجل الشركة. بعرض أحدث أربع.");
            foreach(var row in await rowsHistory.OrderByDescending(x=>x.Date).ThenByDescending(x=>x.Start).ThenByDescending(x=>x.Id).Take(4).ToListAsync(ct))
                reply.Cards.Add(Card(row,DateDetail(row)+" · "+(row.Status switch {"completed"=>T("Completed","مكتمل"), "cancelled"=>T("Cancelled","ملغى"), "confirmed"=>T("Confirmed","مؤكد"),"pending" or "requested"=>T("Awaiting approval","بانتظار الموافقة"), "approved"=>T("Approved","موافق عليه"),_=>row.Status})));
            reply.Actions=[new(T("Open team bookings","افتحي سجل حجوزات الفريق"),"/Companies/Bookings")];
            return (reply,null);
        }

        var waiting=Has(q,@"(?:بده|بدها|مستني|بانتظار).{0,16}موافقه|awaiting approval|pending approval");
        var thru=Has(q,@"\bthis week\b|هالاسبوع|هذا الاسبوع")?today.AddDays(6-(int)today.DayOfWeek):today.AddDays(30);
        if (IsLatest(q))
        {
            var last=await pool.Where(x=>x.Status!="cancelled" && x.Status!="declined" && x.Status!="expired" &&
                (x.Date<today || x.Date==today && (x.Start==null || x.Start<=TimeOnly.FromDateTime(jordan))))
                .OrderByDescending(x=>x.Date).ThenByDescending(x=>x.Start).ThenByDescending(x=>x.Id).FirstOrDefaultAsync(ct);
            reply.Message=last is null?T("No past company booking was found.","ما لقيت حجز سابق للشركة.")
                :T("Here's the latest company booking that already started.","هاد آخر حجز للشركة مرّ موعد بدايته.");
            if(last is not null)
            {
                reply.Cards=[Card(last,DateDetail(last))];
                reply.Suggestions=ar?["لأي يوم؟","قديش المبلغ؟"]:["What date was it?","How much was it?"];
            }
            reply.Actions=[new(T("Open team bookings","افتحي حجوزات الفريق"),"/Companies/Bookings")];
            return (reply,null);
        }
        var fromDay=IsWeek(q)?today.AddDays(7-(int)today.DayOfWeek):today;
        if (IsWeek(q)) thru=fromDay.AddDays(6);
        var exactDay=RoomDate(request.Prompt);
        if(exactDay==DateOnly.MinValue)
        {
            reply.Message=T("That date isn't valid. Which date should I check?","هالتاريخ مش صالح. لأي يوم أشيّك على حجوزاتكم؟");
            return (reply,null);
        }
        if(exactDay.HasValue) fromDay=thru=exactDay.Value;
        var clock=TimeOnly.FromDateTime(jordan);
        var rows=pool.Where(x=>x.Date>=fromDay && x.Date<=thru &&
            x.Status!="cancelled" && x.Status!="declined" && x.Status!="expired" && (exactDay.HasValue || x.Status!="completed") &&
            !(x.Status=="approved" && x.Payment!="paid" && x.PayBy!=null && x.PayBy<=utc) &&
            !(x.Status=="pending" && x.ReviewBy!=null && x.ReviewBy<=utc) &&
            (exactDay.HasValue||x.Date>today||x.Start==null||x.Start>clock));
        if(waiting)rows=rows.Where(x=>x.Status=="pending"||x.Status=="requested");
        var total=await rows.CountAsync(ct);
        reply.Message=waiting?T($"{total} company requests awaiting provider approval.", $"في **{total}** طلبات للشركة بانتظار موافقة مقدم الخدمة.")
            : T($"{total} upcoming company reservations ({fromDay:dd/MM}–{thru:dd/MM}).",$"في **{total}** حجوزات جاية للشركة من {fromDay:dd/MM} لـ{thru:dd/MM}.");
        if(exactDay.HasValue && !waiting)
            reply.Message=T($"{total} company bookings recorded for {exactDay:dd/MM/yyyy}.",$"في **{total}** حجوزات للشركة بتاريخ **{exactDay:dd/MM/yyyy}**.");
        var nextOnly=WantsNext(q) && !Has(q,@"حجوزات|\b(?:bookings|reservations|sessions)\b") && !exactDay.HasValue && !waiting && !IsWeek(q);
        foreach(var row in await rows.OrderBy(x=>x.Date).ThenBy(x=>x.Start).ThenBy(x=>x.Id).Take(nextOnly?1:4).ToListAsync(ct))
        {
            var status=row.Status switch {
                "pending" or "requested"=>T("Awaiting approval","بانتظار الموافقة"),
                "approved"=>T("Approved","موافق عليه"),
                "confirmed"=>T("Confirmed","مؤكد"),_=>row.Status};
            var payment=row.Payment switch {"paid"=>T("Paid","مدفوع"),"unpaid"=>T("Unpaid","غير مدفوع"),"invoiced"=>T("On a company invoice","على فاتورة الشركة"),_=>row.Payment};
            reply.Cards.Add(Card(row,$"{row.Date:dd/MM/yyyy}"+(row.Start is { } start?$" · {start:HH:mm}":"")+" · "+status+" · "+payment));
        }
        if(nextOnly)
            reply.Message=total==0?T("Your company has no upcoming reservations.","ما في حجز جاي للشركة حاليًا.")
                :T("Here is your next company booking.","هاد أقرب حجز جاي للشركة.");
        if (total == 0 && !nextOnly && !waiting && !exactDay.HasValue && !IsWeek(q) && !Has(q, @"\bthis week\b|هالاسبوع|هذا الاسبوع"))
        {
            var recent=await pool.Where(x=>x.Status!="cancelled"&&x.Status!="declined"&&x.Status!="expired"&&x.Date<=today)
                .OrderByDescending(x=>x.Date).ThenByDescending(x=>x.Start).ThenByDescending(x=>x.Id).FirstOrDefaultAsync(ct);
            if (recent is not null)
            {
                reply.Message=T("No upcoming reservations. Here's the last recorded company booking so you can review it.",
                    "ما في حجوزات جاية حاليًا. هاد آخر حجز مسجّل للشركة إذا بدك تراجعيه.");
                var status=recent.Status=="completed"?T("Completed","مكتمل"):recent.Status=="confirmed"?T("Confirmed","مؤكد"):"";
                var payment=recent.Payment=="paid"?T("Paid","مدفوع"):recent.Payment=="invoiced"?T("Company invoice","على فاتورة الشركة"):"";
                reply.Cards.Add(Card(recent,string.Join(" · ", new[]{DateDetail(recent),status,payment}.Where(v=>v.Length>0))));
            }
        }
        if(reply.Cards.Count>0) reply.Suggestions=ar?["لأي يوم؟","قديش المبلغ؟"]:["What date is it?","How much is it?"];
        else if(nextOnly) reply.Suggestions=ar?["بدي أعمل حجز جديد","شو آخر حجز لفريقنا؟"]:["Make a new booking","Last team booking"];
        else reply.Suggestions=ar?["دورلي على غرفة للفريق","دفعات مستحقة"]:["Find a room for our team","Payments due"];
        reply.Actions=[new(T("Open team bookings","افتحي حجوزات الفريق"),"/Companies/Bookings")];
        return (reply,null);

        AssistantCard Card(CompanyRow x,string detail)=>new((x.Kind=="spaces"?"B-":"S-")+x.Id+" · "+x.Name,detail,
            Money(x.Total),new(T("Review booking","راجعي الحجز"),$"/Companies/Bookings/Details/{x.Id}?kind={x.Kind}"));
    }

    private static string DateDetail(CompanyRow row)=>row.Date.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture)+(row.Start is { } start?$" · {start:HH:mm}":"");
    private static string LocalTime(DateTime time)=>TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(time,DateTimeKind.Utc),BookingTime.Jordan).ToString("dd/MM/yyyy HH:mm",CultureInfo.InvariantCulture);
    private sealed class CompanyRow
    {
        public int Id {get;set;}
        public string Kind {get;set;}="";
        public string Name {get;set;}="";
        public DateOnly Date {get;set;}
        public TimeOnly? Start {get;set;}
        public string Status {get;set;}="";
        public string Payment {get;set;}="";
        public DateTime? PayBy {get;set;}
        public DateTime? ReviewBy {get;set;}
        public DateTime? PaidAt {get;set;}
        public decimal Total {get;set;}
    }
}

