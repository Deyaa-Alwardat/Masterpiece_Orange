using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static partial class CompanyChat
{
    internal const string Team = "company_team", Budget = "company_budget", Profile = "company_profile",
        Invoices = "company_invoices", Overview = "company_overview", History = "company_history",
        Private = "company_private", Unknown = "company_unknown";

    internal static readonly string[] SemanticTopics =
        [Team, Budget, Profile, Invoices, Overview, History, Spend, Pay, Work, Room, Change, Menu, "other"];

    internal static bool CouldFollowRecord(string text)
        => Has(Clean(text),@"^(?:و|طيب\s*)?(?:هو|هي|هوه|هاد|هاذ|هدا|هاي|ذلك|لسا|بعدها|and|how much|what time|was it|is it)(?:\s|$)");
    // A model classification selects an approved operation only when the question independently
    // supports that subject. No model-provided facts, filters, record IDs or SQL are accepted.
    internal static bool SupportsSemanticTopic(string intent,string text,AssistantConversation.State? prior)
    {
        var q=Clean(text);
        if (Has(q,@"توقع|تنبؤ|لو فرضنا|خمن|تخيل|لون|شعار|forecast|predict|guess|hypothetical")) return false;
        if (prior?.Intent==intent && Has(q,@"^(?:و|طيب\s*)?(?:الباقي|المتبقي|عددهم|مين هم|والتفاصيل|remaining|who are they|more details)$")) return true;
        return intent switch
        {
            Team=>Has(q,@"عضو|اعضاء|موظف|فريق|زميل|كوادر|headcount|member|employee|colleague|team"),
            Budget=>Has(q,@"ميزاني|موازن|سقف.{0,10}مال|حد.{0,12}(?:صرف|انفاق)|budget|spending limit|financial ceiling"),
            Profile=>Has(q,@"اسم|هويه|مدينه|مقر|قطاع|مجال|ويب|موقع|اعتماد|بيانات|name|industry|sector|city|website|approval|profile") &&
                Has(q,@"شرك|منظمه|company|organization|business|firm"),
            Invoices=>Has(q,@"فاتور|فواتير|كشف حساب|invoice|billing"),
            Overview=>Has(q,@"ملخص|لمحه|نظره عامه|وضع.{0,15}شرك|summary|overview|snapshot"),
            Spend=>Has(q,@"صرف|دفعنا|مدفوعاتنا|انفاق|تكاليفنا|spending|expenses|paid|spent"),
            Pay=>Has(q,@"مستحق|ندفع|نسد|دين|دفعات|التزام مالي|owe|outstanding|payable"),
            Work or History=>Has(q,@"حجز|حجوزات|مواعيدنا|جلساتنا|booking|reservation|appointment|session"),
            Room=>Has(q,@"غرف|مساح|مكتب|حجز جديد|room|workspace|desk|new booking"),
            Change=>Has(q,@"غير موعد|تاجيل|تغيير الحجز|اعدل حجز|اغير|reschedule|change booking"),
            Menu=>Has(q,@"تساعد|شو بتعمل|شو بتقدم|مساعد|help|can you do"),
            _=>false
        };
    }

    internal static bool VerifiedReferenceRequest(string prompt)
    {
        var q=Regex.Replace(Clean(prompt),@"(?<![\p{L}\p{Nd}-])(?:b|bk|s|ex)\s*[-–—#]\s*[0-9٠-٩۰-۹]{1,9}(?![\p{L}\p{Nd}-])","");
        q=Regex.Replace(q,@"\s+"," ").Trim(' ',':','،','؟','?');
        return q.Length==0 || AssistantRecordFollowup.Field(q) is not null ||
            Has(q,@"^(?:تفاصيل(?: حجز| الحجز| الجلسه)?|الحجز|الجلسه|حجز|متي|وين|كم|قديش|شو وضع|شو حاله|سعر(?: الحجز)?|موعد(?: الحجز)?|هل اندفع|status|details|booking details|price|when|where)$");
    }

    internal static AssistantIntent? VerifiedPublicRoute(AssistantRequest request)
    {
        var q=Clean(request.Prompt);
        if(Has(q,@"^(?:وين|كيف|من وين).{0,35}(?:التقارير|تقرير|reports?)|\b(?:open|download|find|where).{0,24}\breports?\b"))
            return new("buyer_reports","recent",null);
        if(Has(q,@"(?:دور|ابحث|بدي|بدنا|رشح|اقترح|في).{0,24}(?:خبير|استشاري)|(?:find|recommend|looking for|need).{0,24}(?:expert|consultant)"))
            return new("match","recent",null,request.Prompt);
        if(Has(q,@"(?:دوام|ساعات عمل|متي.{0,15}(?:بتفتح|بتسكر)).{0,30}(?:مساح|ورك|workspace)|(?:workspace|coworking).{0,20}(?:hours|open|close)"))
            return new("workspace_hours","upcoming",null,request.Prompt);
        if (Has(q,@"^(?:طيب\s+)?(?:كيف|وين|من وين|شو طريقه|شو طرق|how|where|which payment|what payment)\b"))
        {
            var guide=PlatformGuide.Detect(request.Prompt);
            if(guide is "payments" or "profile" or "contact" or "booking" or "cancellation" or "notifications" or "session" or "approvals")
                return new("guide","upcoming",null,guide);
        }
        return null;
    }

    private static bool WantsCheap(string q) => Has(q, @"ارخص|اقل سعر|اوفر|cheapest|lowest price|least expensive");

    private static string? InsightsIntent(string q, AssistantConversation.State? prior)
    {
        if (Has(q,@"(?:شركه|شركتهم|فريق).{0,16}(?:ثانيه|تانيه|اخر[ي]|غير شركتنا)|(?:another|other|different) (?:company|organization|team)|هويه|رقم ضريبي|رقم البطاقه|باسورد|كلمه السر|password|credit card number|tax id")) return Private;
        if (Has(q,@"(?:لون|تصميم)\s+(?:ال)?شعار|\b(?:logo color|logo colour|brand colors|brand colours)\b")) return Unknown;
        if (Has(q,@"عدد.{0,16}(?:اعضاء|موظفي|الموظفين|فريقنا|افراد)|(?:كم|قديش).{0,10}(?:عضو|اعضاء|موظف).{0,16}(?:الشركه|الفريق|عنا)|(?:مين|من).{0,12}(?:بالفريق|في الفريق|بفريقنا|عنا بالفريق)|(?:اعضاء|موظفي|فريق) (?:الشركه|فريقنا)|^فريقنا$|team members|team headcount|how (?:many|big).{0,28}(?:employees|members|team)|who.{0,16}(?:on|in) (?:my|our|the) team")) return Team;
        if (prior?.Intent == Team && Has(q,@"^(?:و)?(?:مين|اسماؤهم|عددهم|كم واحد|how many|who)$")) return Team;
        if (Has(q,@"ميزانيه|ميزانيت|موازنه|سقف.{0,8}(?:المالي|الصرف|الانفاق)|حد.{0,8}(?:المالي|الصرف|الانفاق)|budget|(?:كم|قديش).{0,8}(?:باقي|ضال).{0,12}(?:للشركه|من الحد)") ||
            prior?.Intent == Budget && Has(q,@"^(?:و)?(?:الباقي|قديش باقي|كم باقي|المتبقي|what.s left|remaining)$")) return Budget;
        if (Has(q,@"(?:ملخص|وضع|نظره عامه|لوحه).{0,14}(?:الشركه|شركتنا|الفريق)|company overview|company summary|how is our company doing")) return Overview;
        if (Has(q,@"(?:اسم|بيانات|معلومات|قطاع|مجال|عنوان|مدينه|حاله|موقع).{0,15}(?:الشركه|شركتنا|شركتي)|(?:الشركه|شركتي|شركتنا).{0,16}(?:معتمده|مصدقه|مفعله)|company profile|company status|our (?:company name|industry|website|city)|what industry")) return Profile;
        if (prior?.Intent == Profile && Has(q,@"^(?:و)?(?:المدينه|الموقع|الاسم|المجال|الحاله|وين مقرها|city|website|status|industry)$")) return Profile;
        if (Has(q,@"(?:فواتير|فاتوره|الفواتير|الفاتوره|invoices?|billing statement)") &&
            !Has(q,@"كيف.{0,18}(?:ادفع|ندفع)|how (?:do|can) (?:we|i) pay")) return Invoices;
        if (Has(q,@"(?:سجل|تاريخ|كل|السابقه|القديمه|الماضيه).{0,16}(?:حجز|حجوزات|جلسات)|حجوزات.{0,16}(?:السابقه|القديمه|الماضيه|هالشهر|الشهر الماضي)|booking history|past bookings|all company (?:bookings|reservations)|completed bookings")) return History;
        if (WantsCheap(q) && Has(q,@"مساح|مسحه|غرف|مكتب|workspace|meeting room|office|desk")) return Room;
        return null;
    }

    private static async Task<bool> TryInsightsAsync(NexusDbContext db,IQueryable<Company> own,AssistantReply reply,
        string intent, string q, DateOnly today, DateTime utc, CancellationToken ct)
    {
        var ar=reply.Language=="ar";
        string T(string en,string arabic)=>ar?arabic:en;
        if (intent is Private or Unknown)
        {
            reply.Kind="clarification";
            reply.Source=string.Empty;
            reply.Message=intent==Private ? T("I can only discuss information available to your company account. I don't share private data for other companies or sensitive identifiers.",
                "بقدر أحكي عن بيانات شركتك المسموح فيها بس. ما بعرض بيانات شركة ثانية أو أرقام حسّاسة.")
                : T("I don't know. I couldn't verify that in NEXUS. Which company topic or record do you mean?",
                    "ما بعرف. ما عندي معلومة موثوقة في NEXUS بتجاوب هالسؤال. أي موضوع أو سجل بالشركة قصدك؟");
            if(intent==Unknown) reply.Suggestions=ar?["ملخص الشركة","أعضاء الشركة","الفواتير"]:["Company overview","Team members","Invoices"];
            return true;
        }
        if(intent is not (Team or Budget or Profile or Invoices or Overview)) return false;
        var members=db.CompanyMembers.AsNoTracking().Where(m=>own.Any(c=>c.Id==m.CompanyId));
        var invoices=db.CompanyInvoices.AsNoTracking().Where(i=>own.Any(c=>c.Id==i.CompanyId) && i.Status!="draft");
        var unpaid=invoices.Where(i=>i.Total>0 && (i.Status=="issued"||i.Status=="overdue"));
        if(intent==Team)
        {
            var count=await members.CountAsync(ct);
            reply.Message=count==1?T("There is **one** member or contact in your company team directory (**1**).","في **1** عضو أو جهة اتصال مسجّلة بفريق شركتك في NEXUS.") : T($"There are **{count}** members or contacts in your company team directory.",
                $"في **{count}** أعضاء أو جهات اتصال مسجّلين بفريق شركتك في NEXUS.");
            foreach(var member in await members.OrderBy(m=>m.Name).ThenBy(m=>m.Id).Take(5).Select(m=>new {m.Name,m.JobTitle,m.IsAdmin}).ToListAsync(ct))
                reply.Cards.Add(new(member.Name,member.JobTitle??T("No title recorded","ما في مسمّى وظيفي مسجّل"),member.IsAdmin?T("Company administrator","مسؤول الشركة"):"",null));
            reply.Actions=[new(T("Open team directory","افتحي فريق الشركة"),"/Companies/Organisation/Team")];
            return true;
        }
        if(intent==Profile)
        {
            var company=await own.Select(c=>new {c.Name,c.City,c.Industry,c.Website,c.SizeRange}).SingleAsync(ct);
            reply.Message=T($"Your linked company is **{company.Name}**. Its NEXUS account is approved.",
                $"اسم شركتك المسجّل **{company.Name}**، وحسابها معتمد على NEXUS.");
            void Entry(string title,string? v,string en,string arabic)=>reply.Cards.Add(new(title,v??T(en,arabic),"",null));
            Entry(T("City","المدينة"),company.City,"No city saved","المدينة مش مسجّلة");
            Entry(T("Industry","المجال"),company.Industry,"No industry saved","المجال مش مسجّل");
            Entry(T("Website","الموقع الإلكتروني"),company.Website,"No website saved","الموقع مش مسجّل");
            Entry(T("Company size","حجم الشركة"),company.SizeRange,"No size range saved","حجم الشركة مش مسجّل");
            reply.Actions=[new(T("Open company profile","افتحي ملف الشركة"),"/Companies/Profile")];
            return true;
        }
        if(intent==Invoices)
        {
            var onlyPaid=Has(q,@"مدفوعه|سددناها|\bpaid\b") && !Has(q,@"(?:غير|مش|مو|ما)\s*مدفوع|ما\s*اندفع|unpaid|not\s+paid");
            var onlyOpen=Has(q,@"مستحق|مفتوح|متاخر|(?:غير|مش|مو|ما)\s*مدفوع|ما\s*اندفع|open|unpaid|not\s+paid|overdue");
            var onlyOverdue=Has(q,@"متاخر|overdue");
            var list=onlyPaid?invoices.Where(i=>i.Status=="paid"):onlyOpen?unpaid:invoices;
            if(onlyOverdue) list=list.Where(i=>i.Status=="overdue"||i.DueAt!=null&&i.DueAt<utc);
            var counts=await list.GroupBy(i=>i.Status).Select(g=>new { Status=g.Key,Count=g.Count() }).ToListAsync(ct);
            var count=counts.Sum(g=>g.Count);
            var filteredTotal=await list.SumAsync(i=>(decimal?)i.Total,ct)??0m; reply.Message=count==0?T("No matching company invoices.","ما في فواتير لشركتك مطابقة لهالسؤال.")
                :onlyOpen?T($"Your company has {count} matching unpaid invoices, totaling {filteredTotal:0.00} JOD. Up to four latest are shown below.",$"على شركتك {count} فاتورة غير مدفوعة مطابقة للسؤال، بإجمالي {filteredTotal:0.00} JOD. هاي أحدث أربع."):T($"I found **{count}** company invoices, totaling {filteredTotal:0.00} JOD. Up to four are shown below.",$"لقيت **{count}** فواتير لشركتك بإجمالي {filteredTotal:0.00} JOD. بعرض أحدث أربع هون.");
            foreach(var row in await list.OrderByDescending(i=>i.IssuedAt??i.CreatedAt).ThenByDescending(i=>i.Id).Take(4)
                .Select(i=>new {i.Id,i.InvoiceNumber,i.Status,i.DueAt,i.Total,i.Currency}).ToListAsync(ct))
            {
                var status=row.Status switch {"paid"=>T("Paid","مدفوعة"),"overdue"=>T("Overdue","متأخرة"),
                    "issued" when row.DueAt<utc=>T("Overdue","متأخرة"),"issued"=>T("Open","مفتوحة"),
                    "cancelled" or "void"=>T("Cancelled","ملغاة"),_=>row.Status};
                if(row.DueAt.HasValue) status+=T(" · Due "," · الاستحقاق ")+LocalTime(row.DueAt.Value);
                reply.Cards.Add(new(row.InvoiceNumber,status,$"{row.Total:0.00} {row.Currency}",
                    new(T("Review invoice","راجعي الفاتورة"),$"/Companies/Organisation/Invoice/{row.Id}")));
            }
            reply.Actions=[new(T("Open company invoices","افتحي فواتير الشركة"),"/Companies/Organisation/Invoices")];
            reply.Suggestions=ar?["الفواتير المفتوحة","الفواتير المدفوعة"]:["Open invoices","Paid invoices"];
            return true;
        }

        var first=new DateOnly(today.Year,today.Month,1); var end=first.AddMonths(1);
        var config=await own.Select(c=>new {c.Name,c.MonthlyBudget}).SingleAsync(ct);
        var reservations=db.Bookings.AsNoTracking().Where(x=>x.Payer=="company" && own.Any(c=>c.Id==x.CompanyId));
        var sessions=db.Consultations.AsNoTracking().Where(x=>x.Payer=="company" && own.Any(c=>c.Id==x.CompanyId));
        var spacesAmount=await reservations.Where(x=>x.BookingDate>=first&&x.BookingDate<end &&
            (x.PaymentStatus=="paid"||x.PaymentStatus=="invoiced") &&
            (x.Status=="confirmed"||x.Status=="completed"||x.Status=="cancelled"&&x.CancelPenalty>0))
            .SumAsync(x=>(decimal?)(x.Status=="cancelled"?x.CancelPenalty:x.TotalFee),ct)??0;
        var expertAmount=await sessions.Where(x=>x.SessionDate>=first&&x.SessionDate<end &&
            (x.PaymentStatus=="paid"||x.PaymentStatus=="invoiced") &&
            (x.Status=="confirmed"||x.Status=="completed"||x.Status=="cancelled"&&x.CancelPenalty>0))
            .SumAsync(x=>(decimal?)(x.Status=="cancelled"?x.CancelPenalty:x.TotalFee),ct)??0;
        var committed=spacesAmount+expertAmount;
        var balance=config.MonthlyBudget-committed;
        if(intent==Overview)
        {
            var count=await members.CountAsync(ct);
            var open=await unpaid.CountAsync(ct);
            reply.Message=T($"**{config.Name}** is approved. There are **{count}** team contacts and **{open}** open invoices.",
                $"شركة **{config.Name}** معتمدة. في **{count}** أعضاء أو جهات اتصال بالفريق، و**{open}** فواتير مفتوحة.");
            reply.Suggestions=ar?["أعضاء الشركة","ميزانية الشركة","الفواتير المفتوحة","حجوزات الفريق"]:["Team members","Company budget","Open invoices","Team bookings"];
        }
        else
        {
            reply.Message=config.MonthlyBudget<=0
                ?T($"No monthly budget is set. Confirmed commitments for {first:yyyy-MM}: **{Money(committed)}**.",
                    $"ما في ميزانية شهرية محددة. التزامات الشركة في **{first:yyyy-MM}** هي **{Money(committed)}**.")
                :balance<0
                    ?T($"This month's commitments exceed the budget by **{Money(-balance)}**.",$"التزامات الشهر متجاوزة الميزانية بـ **{Money(-balance)}**.")
                    :T($"Remaining monthly budget: **{Money(balance)}**.",$"المتبقي من ميزانية الشهر: **{Money(balance)}**.");
            if(config.MonthlyBudget>0) reply.Cards.Add(new(T("Monthly budget","الميزانية الشهرية"),first.ToString("yyyy-MM"),Money(config.MonthlyBudget),null));
        }
        reply.Cards.Add(new(T("Monthly commitments","التزامات الشهر"),T("By booking date; paid or invoiced. Not a second charge.","حسب تاريخ الحجز، للمدفوع أو المفوتر. ما بنضيف الفواتير مرة ثانية."),Money(committed),null));
        reply.Actions=[new(T("Open company dashboard","افتحي لوحة الشركة"),"/Companies/Dashboard")];
        return true;
    }
}