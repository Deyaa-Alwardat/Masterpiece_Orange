using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminOpenAssistant
{
    internal static readonly string[] Focuses = ["all", "approvals", "transfers", "payouts", "support", "deadlines"];
    internal static AssistantIntent? Match(AssistantRequest request)
    {
        var text = PlatformGuide.Clean(request.Prompt);
        bool Has(string regex) => Regex.IsMatch(text, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var why = Has(@"ليش|لماذا|سبب|why|how come");
        var expert = Has(@"خبير|خبراء|خبرا|اكسبيرت|\bexperts?\b");
        var explicitReference = Regex.IsMatch(text, @"(?:nx|bk?|ex|invref)\s*[-‑–]\s*[0-9٠-٩]+", RegexOptions.IgnoreCase);
        var financial = Has(@"عمول|فلوس|مبلغ|رسوم|ايراد|ارباح|revenue|money|payment amount|commission");
        var previousExpert = (request.PreviousIntent is "admin_directory_count" or "admin_expert_visibility")
            && request.PreviousQuestions.Any(q => AdminDirectoryCount.Match(q) == "experts" || Regex.IsMatch(PlatformGuide.Clean(q), @"خبير|خبراء|expert", RegexOptions.IgnoreCase));
        if (why && !explicitReference && !financial &&
            (expert && Has(@"ظاهر|مخفي|عدد|بس|واحد|موقع|دليل|visible|listed|hidden|only|how many") ||
             previousExpert && !expert && Has(@"(?:واحد|بس|هيك|هالعدد)|only one|why so few")))
            return new("admin_expert_visibility", "upcoming", null);

        var payout = Has(@"طلب.{0,12}سحب|طلبات السحب|سحوبات|payout|withdrawal");
        var support = Has(@"تذكر.{0,16}دعم|دعم فني|طلبات الدعم|support ticket|support inbox");
        var applications = Has(@"طلبات.{0,12}(?:الموافق|انضمام|التوثيق)|طلبات التسجيل|applications|approval queue");
        var deadlines = Has(@"(?:مهل|موعد).{0,10}الدفع|payment deadline|expiring payments");
        var broad = Has(@"(?:شو|ايش|ايش|ماذا|وين).{0,26}(?:اعمل|ابدا|اراجع|اتابع|شغلي|الاولويه|الاولوي[هة])|(?:شو|ايش).{0,24}(?:بده متابع|يحتاج متابع)|what.{0,20}(?:needs attention|review first|should i review|my priorities)|وين.{0,12}وصل.{0,18}المتراكم|المتراكم.{0,24}وين.{0,12}وصل|where should i start|pending work|follow.up queue");
        var narrow = Has(@"كم|عدد|ورجيني|شو|راجع|اعرض|معلق|مفتوح|انتظار|pending|open|how many|show|check|list");
        if (!explicitReference && (broad || narrow && (payout || support || applications || deadlines)))
        {
            var focus = (payout, support, applications, deadlines) switch
            {
                (true, false, false, false) => "payouts",
                (false, true, false, false) => "support",
                (false, false, true, false) => "approvals",
                (false, false, false, true) => "deadlines",
                _ => "all"
            };
            return new("admin_work_queue", "pending", null, focus);
        }
        return null;
    }

    internal static AssistantReply Clarify(bool ar) => new()
    {
        Intent = "help", Kind = "clarification",
        Message = ar ? "شو بدك أراجع داخل NEXUS: حجوزات، موافقات، حسابات، ولا إيرادات؟ إذا قصدك سجل معيّن، اكتبي رقمه."
            : "What should I check in NEXUS: bookings, approvals, accounts, or revenue? Include the record number if you mean a specific record.",
        Suggestions = ar ? ["شو بده متابعة هسا؟", "كم خبير ظاهر بالموقع؟", "وين وصل الحجز B-1؟"]
            : ["What needs attention now?", "How many experts are listed?", "Check booking B-1"]
    };

    internal static async Task<AssistantReply> VisibilityAsync(NexusDbContext db, User account, bool ar, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        string T(string en, string arabic) => ar ? arabic : en;
        var visible = await new ExpertDirectoryService(db).VisibleProfiles().CountAsync(ct);
        var total = await db.Experts.CountAsync(ct);
        var pending = await db.ApprovalRequests.AsNoTracking()
            .Where(a=>a.Status=="pending" && a.Kind=="expert" && a.ExpertId!=null).Select(a=>a.ExpertId).Distinct().CountAsync(ct);
        var unavailable = Math.Max(0, total - visible);
        var detail = T("The public directory only shows approved expert profiles with active expert accounts.",
            "الدليل بعرض بس الخبراء المعتمَدين اللي حساباتهم نشطة.");
        if (total == visible)
            detail += T(" All saved profiles meet that rule right now.", " كل الملفات المسجّلة ظاهرة هسا؛ ما في ملفات مخفيّة من العدد.");
        else
            detail += T($" {unavailable} saved profiles do not currently meet that rule.", $" في {unavailable} ملف مسجّل مش ظاهر هسا.");
        return new()
        {
            Intent = "admin_expert_visibility", Kind = "finance-review", Title = T("Expert visibility", "ظهور الخبراء"),
            Source = T("Public directory eligibility and applications", "شروط دليل الخبراء وطلبات التوثيق"),
            Message = T($"Experts visible on the site: {visible}.", $"الخبراء الظاهرين بالموقع: {visible}."),
            Cards = [new AssistantCard(T("Why this count?", "ليش طلع هالعدد؟"), detail, null, null)
                { Facts = [new(T("Saved profiles", "ملفات مسجّلة"), total.ToString(CultureInfo.InvariantCulture)),
                           new(T("Pending expert reviews", "ملفات بانتظار مراجعة"), pending.ToString(CultureInfo.InvariantCulture))] }]
        };
    }

    internal static async Task<AssistantReply> QueueAsync(NexusDbContext db, User account, string? focus, bool ar, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        focus = Focuses.Contains(focus) ? focus : "all";
        string T(string en, string arabic) => ar ? arabic : en;
        bool Include(string key) => focus == "all" || focus == key;
        var areas = new List<(string Label,int Count,string Detail,string Url)>();
        if (Include("deadlines"))
        {
            var now = DateTime.UtcNow; var until = now.AddHours(24);
            var approvals = await db.Bookings.CountAsync(b=>b.Status=="pending" && b.ReviewBy>now && b.ReviewBy<=until,ct);
            var payments = await db.Bookings.CountAsync(b=>b.Status=="approved" && (b.PaymentStatus=="unpaid"||b.PaymentStatus=="invoiced") && b.PayBy>now && b.PayBy<=until,ct);
            payments += await db.Consultations.CountAsync(c=>c.Status=="approved" && (c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced") && c.PayBy>now && c.PayBy<=until,ct);
            areas.Add((T("Deadlines in 24 hours", "مهل بتنتهي خلال 24 ساعة"), approvals+payments,
                T($"{approvals} booking review deadlines; {payments} payment deadlines.", $"{approvals} مهلة موافقة و{payments} مهلة دفع."), "/Admin/Financials/Report"));
        }
        if (Include("transfers"))
        {
            var n=await db.PaymentAttempts.CountAsync(p=>p.Provider=="bank_transfer" && p.InvoiceId!=null && p.Status=="pending",ct);
            areas.Add((T("Company transfers", "حوالات الشركات"), n, T("Match the reference to its invoice and verify receipt separately.","طابقي المرجع مع الفاتورة وتأكدي من وصوله بشكل منفصل."),
                "/Admin/Financials?tab=invoices&state=pending"));
        }
        if (Include("approvals"))
        {
            var n=await db.ApprovalRequests.CountAsync(a=>a.Status=="pending",ct);
            areas.Add((T("Approval requests", "طلبات الموافقة"), n, T("Review the application and its evidence before deciding.","راجعي الطلب والمرفقات قبل القرار."),
                "/Admin/Approvals"));
        }
        if (Include("payouts"))
        {
            var n=await db.Payouts.CountAsync(p=>p.Status=="requested"||p.Status=="approved",ct);
            areas.Add((T("Open payout requests", "طلبات سحب مفتوحة"), n, T("Requested or approved payouts not yet recorded as paid.","طلبات سحب مستلمة أو معتمدة ولسا مش مسجّلة كمدفوعة."),
                "/Admin/Financials?tab=payouts&state=pending"));
        }
        if (Include("support"))
        {
            var n=await db.SupportTickets.CountAsync(s=>s.Status=="open",ct);
            areas.Add((T("Open support tickets", "طلبات الدعم المفتوحة"), n, T("Support messages with an open status.","طلبات الدعم اللي حالتها مفتوحة."),
                "/Admin/Settings#support"));
        }

        var next = areas.FirstOrDefault(a=>a.Count>0);
        var result = new AssistantReply
        {
            Intent="admin_work_queue", Kind="finance-review", Source=T("Live NEXUS queues","قوائم المتابعة الحالية في NEXUS"),
            Message = next.Count>0 ? T("Start with: ", "ابدئي بـ: ") + next.Label + "."
                : focus == "all" ? T("Nothing needs attention in the monitored queues right now.", "حاليًا ما في شي بده متابعة بالقوائم اللي فحصتها.")
                : T("Current count: 0.", "حاليًا العدد صفر.")
        };

        // A selected queue returns individual current records, not the same count card.
        if (focus == "support")
        {
            var rows = await db.SupportTickets.AsNoTracking().Where(t=>t.Status=="open")
                .OrderByDescending(t=>t.CreatedAt).ThenByDescending(t=>t.Id).Take(6)
                .Select(t=>new {t.Id,t.Subject,t.Category,t.CreatedAt}).ToListAsync(ct);
            var total = await db.SupportTickets.CountAsync(t=>t.Status=="open",ct);
            result.Title=T("Open support requests","\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062f\u0639\u0645 \u0627\u0644\u0645\u0641\u062a\u0648\u062d\u0629");
            result.Message=T($"Open support requests: {total}. Showing the latest {rows.Count}.",$"\u0637\u0644\u0628\u0627\u062a \u0627\u0644\u062f\u0639\u0645 \u0627\u0644\u0645\u0641\u062a\u0648\u062d\u0629: {total}. \u0647\u0627\u064a \u0623\u062d\u062f\u062b {rows.Count} \u0637\u0644\u0628\u0627\u062a.");
            foreach(var row in rows)
                result.Cards.Add(new AssistantCard($"#{row.Id} \u00b7 {row.Subject}",T("Category: ","\u0627\u0644\u062a\u0635\u0646\u064a\u0641: ")+row.Category,T("Open","\u0645\u0641\u062a\u0648\u062d"),
                    new AssistantLink(T("Open request","\u0641\u062a\u062d \u0627\u0644\u0637\u0644\u0628"),$"/Admin/Support?status=open&request={row.Id}#support-detail"))
                    { Facts=[new(T("Created (Amman)","\u0648\u0642\u062a \u0627\u0644\u0625\u0631\u0633\u0627\u0644 (\u0639\u0645\u0651\u0627\u0646)"),row.CreatedAt.AddHours(3).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture))] });
            result.Actions.Add(new(T("Open support inbox","\u0641\u062a\u062d \u0635\u0646\u062f\u0648\u0642 \u0627\u0644\u062f\u0639\u0645"),"/Admin/Support?status=open"));
            return result;
        }
        if (focus == "deadlines")
        {
            var now = DateTime.UtcNow; var until = now.AddHours(24);
            var review = await db.Bookings.AsNoTracking().Where(b=>b.Status=="pending" && b.ReviewBy>now && b.ReviewBy<=until)
                .OrderBy(b=>b.ReviewBy).Take(6).Select(b=>new {b.Id,Due=b.ReviewBy!.Value}).ToListAsync(ct);
            var bookingPay = await db.Bookings.AsNoTracking().Where(b=>b.Status=="approved" && (b.PaymentStatus=="unpaid"||b.PaymentStatus=="invoiced") && b.PayBy>now && b.PayBy<=until)
                .OrderBy(b=>b.PayBy).Take(6).Select(b=>new {b.Id,Due=b.PayBy!.Value}).ToListAsync(ct);
            var sessionPay = await db.Consultations.AsNoTracking().Where(c=>c.Status=="approved" && (c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced") && c.PayBy>now && c.PayBy<=until)
                .OrderBy(c=>c.PayBy).Take(6).Select(c=>new {c.Id,Due=c.PayBy!.Value}).ToListAsync(ct);
            var upcoming = review.Select(x=>($"B-{x.Id}", x.Due,T("Booking review","\u0645\u0631\u0627\u062c\u0639\u0629 \u062d\u062c\u0632")))
                .Concat(bookingPay.Select(x=>($"B-{x.Id}",x.Due,T("Booking payment","\u062f\u0641\u0639 \u062d\u062c\u0632"))))
                .Concat(sessionPay.Select(x=>($"EX-{x.Id}",x.Due,T("Expert session payment","\u062f\u0641\u0639 \u062c\u0644\u0633\u0629 \u062e\u0628\u064a\u0631"))))
                .OrderBy(x=>x.Due).Take(6).ToArray();
            var total=areas.Sum(x=>x.Count);
            result.Title=T("Deadlines in the next 24 hours","\u0627\u0644\u0645\u0647\u0644 \u062e\u0644\u0627\u0644 24 \u0633\u0627\u0639\u0629");
            result.Message=T($"Upcoming deadlines: {total}. Showing {upcoming.Length} nearest deadlines.",$"\u0639\u062f\u062f \u0627\u0644\u0645\u0647\u0644 \u0627\u0644\u0642\u0627\u062f\u0645\u0629: {total}. \u0647\u0627\u064a \u0623\u0642\u0631\u0628 {upcoming.Length} \u0645\u0647\u0644.");
            foreach(var (reference,due,type) in upcoming)
                result.Cards.Add(new AssistantCard(reference+" \u00b7 "+type,T("Deadline (Amman): ","\u0627\u0644\u0645\u0647\u0644\u0629 (\u0628\u062a\u0648\u0642\u064a\u062a \u0639\u0645\u0651\u0627\u0646): ")+due.AddHours(3).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture),T("Due soon","\u0642\u0631\u064a\u0628\u064b\u0627"),null));
            result.Actions.Add(new(T("Open financial report","\u0641\u062a\u062d \u0627\u0644\u062a\u0642\u0631\u064a\u0631 \u0627\u0644\u0645\u0627\u0644\u064a"),"/Admin/Financials/Report"));
            return result;
        }

        foreach(var area in areas.Where(a=>a.Count>0 || focus!="all"))
            result.Cards.Add(new(area.Label, area.Count > 0 ? area.Detail : T("No open records right now.", "ما في طلبات مفتوحة حاليًا."),
                area.Count.ToString(CultureInfo.InvariantCulture), area.Count>0 ? new(T("Open queue", "عرض القائمة"), area.Url) : null));
        if (focus=="all" && next.Count==0)
            result.Suggestions = ar ? ["كم خبير ظاهر بالموقع؟", "وين وصل الحجز B-1؟", "من وين إجت حصة NEXUS هالأسبوع؟"]
                : ["How many experts are listed?", "Check booking B-1", "Where did NEXUS revenue come from this week?"];
        return result;
    }
}
