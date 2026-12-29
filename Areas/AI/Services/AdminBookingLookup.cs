using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;
using Trace = NEXUS_Masterpiece_Orange.Areas.AI.Services.AdminCompanyBookingAssistant.BookingTrace;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class AdminBookingLookup
{
    private static readonly Regex Reference = new(@"(?<![A-Za-z0-9-])(?<kind>BK?|EX|S)\s*[-‐‑‒–—−]\s*(?<id>[0-9٠-٩۰-۹]{1,10})(?![A-Za-z0-9٠-٩۰-۹-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool HasReference(string question) => Reference.IsMatch(question);
    internal static bool PriceQuestion(string question) => Regex.IsMatch(PlatformGuide.Clean(question),
        @"ليش.{0,12}دفع|كم.{0,12}دفع|فرق|المبلغ|الرسوم|السعر|price|amount|breakdown|charged|billing", RegexOptions.IgnoreCase);

    internal static bool Matches(string question)
    {
        if (Reference.IsMatch(question) || AdminCompanyBookingAssistant.Matches(question)) return true;
        var text = PlatformGuide.Clean(question);
        return Regex.IsMatch(text, @"(?:وين|ليش|حال[هة]|شو|معلق|وقف|موكد|بانتظار|مدفوع).{0,32}(?:حجز|حجوز|جلس|استشار)|(?:حجز|حجوز|جلس|استشار).{0,32}(?:معلق|وقف|موكد|بانتظار|مدفوع)|(?:booking|reservation|session).{0,24}(?:status|stuck|pending|confirmed|paid)|(?:status of|why is|where is).{0,28}(?:booking|reservation|session)", RegexOptions.IgnoreCase);
    }

    private sealed class Seed
    {
        public int Id { get; init; }
        public bool Session { get; init; }
        public string Provider { get; init; } = "";
        public string Payer { get; init; } = "";
        public int? CompanyId { get; init; }
        public DateOnly Date { get; init; }
        public decimal Amount { get; init; }
        public decimal Base { get; init; }
        public decimal Addons { get; init; }
        public decimal Fee { get; init; }
        public decimal Discount { get; init; }
        public string Status { get; init; } = "";
        public string Payment { get; init; } = "";
        public DateTime Created { get; init; }
        public DateTime? ReviewBy { get; init; }
        public DateTime? PayBy { get; init; }
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "admin") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = "admin_company_booking", Kind = "finance-review", Title = T("Booking status", "حالة الحجز"),
            Source = T("NEXUS booking and payment records", "سجلات الحجوزات والدفع في NEXUS") };
        var match = Reference.Match(request.Prompt);
        var prompt = PlatformGuide.Clean(request.Prompt);
        var expert = Regex.IsMatch(prompt, @"جلس|استشار|expert session|consultation", RegexOptions.IgnoreCase);
        var company = Regex.IsMatch(prompt, @"شرك|company", RegexOptions.IgnoreCase);
        var member = Regex.IsMatch(prompt, @"يوزر|عضو|فرد|شخصي|member|personal", RegexOptions.IgnoreCase);
        int? id = null;
        if (match.Success)
        {
            expert = !match.Groups["kind"].Value.StartsWith("B", StringComparison.OrdinalIgnoreCase);
            var digits = new string(match.Groups["id"].Value.Select(c => (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))).ToArray());
            if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                reply.Message = T("Use a booking number like B-2 or a session number like EX-1.", "رقم الحجز مثل B-2، ورقم جلسة الخبير مثل EX-1.");
                return reply;
            }
            id = parsed;
        }

        var bookings = from b in db.Bookings.AsNoTracking()
            join s in db.Spaces.AsNoTracking() on b.SpaceId equals s.Id
            where b.Payer == "user" || b.Payer == "company"
            select new Seed { Id=b.Id, Provider=s.Name, Payer=b.Payer, CompanyId=b.CompanyId, Date=b.BookingDate, Amount=b.TotalFee, Base=b.BaseFee, Addons=b.AddonsFee, Fee=b.ServiceFee, Discount=b.DiscountAmount,
                Status=b.Status, Payment=b.PaymentStatus, Created=b.CreatedAt, ReviewBy=b.ReviewBy, PayBy=b.PayBy };
        var sessions = from c in db.Consultations.AsNoTracking()
            join e in db.Experts.AsNoTracking() on c.ExpertId equals e.Id
            join u in db.Users.AsNoTracking() on e.UserId equals u.Id
            select new Seed { Id=c.Id, Session=true, Provider=u.Name, Payer=c.Payer, CompanyId=c.CompanyId, Date=c.SessionDate, Amount=c.TotalFee, Base=c.BaseFee, Fee=c.ServiceFee, Discount=c.DiscountAmount,
                Status=c.Status, Payment=c.PaymentStatus, Created=c.CreatedAt, PayBy=c.PayBy };
        if (id.HasValue)
        {
            bookings=bookings.Where(b=>b.Id==id.Value);
            sessions=sessions.Where(c=>c.Id==id.Value);
        }
        else if (company || member)
        {
            var payer = company ? "company" : "user";
            bookings=bookings.Where(b=>b.Payer==payer);
            sessions=sessions.Where(c=>c.Payer==payer);
        }
        var useBookings = !expert;
        var useSessions = expert || !id.HasValue && !company && !member;
        var broad = !id.HasValue && Regex.IsMatch(prompt, @"(?:الحجوزات|حجوزات|الجلسات|bookings|reservations|sessions)") &&
            !Regex.IsMatch(prompt, @"(?:موافقه|موافقة|معلق|معلقه|pending|approved|payment|دفع|حاله|حالة|وين وصل|وضع|متاخر|متأخر|stuck|status|confirmed|مدفوع|ملغي|cancelled|اليوم|بكرا|اسبوع|شهر|today|tomorrow|week|month)", RegexOptions.IgnoreCase);
        if (broad)
        {
            var groups = new List<(string Kind,string Status,string Payment,int Count)>();
            if(useBookings) foreach(var g in await bookings.GroupBy(x=>new{x.Status,x.Payment}).Select(g=>new{g.Key.Status,g.Key.Payment,Count=g.Count()}).ToListAsync(ct))
                groups.Add((T("Workspace bookings","حجوزات المساحات"),g.Status,g.Payment,g.Count));
            if(useSessions) foreach(var g in await sessions.GroupBy(x=>new{x.Status,x.Payment}).Select(g=>new{g.Key.Status,g.Key.Payment,Count=g.Count()}).ToListAsync(ct))
                groups.Add((T("Expert sessions","جلسات الخبراء"),g.Status,g.Payment,g.Count));
            reply.Kind="account"; reply.Title=T("Booking overview","ملخص الحجوزات");
            string Status(string raw) => raw switch { "confirmed"=>T("Confirmed","مؤكد"), "completed"=>T("Completed","مكتمل"), "approved"=>T("Approved","موافق عليه"), "pending" or "requested"=>T("Awaiting approval","بانتظار الموافقة"), "cancelled"=>T("Cancelled","ملغى"),"declined"=>T("Declined","مرفوض"),"paid"=>T("Paid","مدفوع"),"unpaid"=>T("Unpaid","غير مدفوع"),"invoiced"=>T("Invoiced","مفوتر"),"refunded"=>T("Refunded","مسترد"),_=>raw};
            reply.Message=T($"There are {groups.Sum(x=>x.Count)} matching reservation records, grouped by current status (not only pending).",$"في {groups.Sum(x=>x.Count)} سجل حجز مطابق، مرتبة حسب الحالة الحالية (مش بس الطلبات المعلقة).");
            foreach(var g in groups.GroupBy(x=>x.Kind)) reply.Cards.Add(new AssistantCard(g.Key,T("Booking and payment status","حالة الحجز والدفع"),g.Sum(x=>x.Count).ToString(),null){Facts=g.Select(x=>new AssistantFact(Status(x.Status)+" · "+Status(x.Payment),x.Count.ToString())).ToList()});
            return reply;
        }
        var rows = new List<Seed>();
        async Task AddAsync(IQueryable<Seed> q, bool historical, bool isSession)
        {
            if (id.HasValue) { rows.AddRange(await q.Take(1).ToListAsync(ct)); return; }
            if (historical) rows.AddRange(await q.OrderByDescending(b=>b.Created).ThenByDescending(b=>b.Id).Take(1).ToListAsync(ct));
            else
            {
                var open = q.Where(b=>b.Status=="pending" || b.Status=="requested" || b.Status=="approved");
                // Expert sessions expose a payment deadline but no workspace review deadline.
                var ranked = isSession ? open.OrderBy(b=>b.PayBy ?? DateTime.MaxValue)
                    : open.OrderBy(b=>b.PayBy ?? b.ReviewBy ?? DateTime.MaxValue);
                rows.AddRange(await ranked.ThenBy(b=>b.Id).Take(3).ToListAsync(ct));
            }
        }
        if (useBookings) await AddAsync(bookings,false,false);
        if (useSessions) await AddAsync(sessions,false,true);
        var latest = rows.Count == 0 && !id.HasValue;
        if (latest)
        {
            if (useBookings) await AddAsync(bookings,true,false);
            if (useSessions) await AddAsync(sessions,true,true);
        }
        if (rows.Count == 0)
        {
            reply.Message = id.HasValue ? T("No booking or session matches that number.", "ما لقيت حجز أو جلسة بهالرقم.")
                : T("There are no matching records yet.", "لسا ما في سجلات مطابقة.");
            return reply;
        }
        reply.Message = latest ? T("Nothing is awaiting approval or payment. Here is the most recent matching record.", "ما في طلب مطابق بانتظار الموافقة أو الدفع. هاي آخر حالة.")
            : T("Here are the next bookings awaiting approval or payment.", "هاي أول الحالات اللي بدها موافقة أو دفع.");

        foreach (var b in latest ? rows.OrderByDescending(r=>r.Created).Take(1) : rows.OrderBy(r=>r.PayBy ?? r.ReviewBy ?? DateTime.MaxValue).ThenBy(r=>r.Id).Take(3))
        {
            var isCompany = b.Payer == "company";
            var invoice = isCompany ? await (from line in db.CompanyInvoiceLines.AsNoTracking()
                             join i in db.CompanyInvoices.AsNoTracking() on line.InvoiceId equals i.Id
                             where (b.Session ? line.ConsultationId == b.Id : line.BookingId == b.Id) && i.CompanyId == b.CompanyId && i.Status != "cancelled"
                             orderby i.Status == "paid" descending, i.Id descending
                             select new { i.Id, i.InvoiceNumber, i.Status }).FirstOrDefaultAsync(ct) : null;
            var companyName = isCompany ? await db.Companies.AsNoTracking().Where(c=>c.Id==b.CompanyId).Select(c=>c.Name).SingleOrDefaultAsync(ct) : null;
            var payments=db.PaymentAttempts.AsNoTracking();
            if(invoice is not null) { var invoiceId=invoice.Id; payments=payments.Where(p=>p.InvoiceId==invoiceId); }
            else if(b.Session) payments=payments.Where(p=>p.ConsultationId==b.Id);
            else payments=payments.Where(p=>p.BookingId==b.Id);
            var attempts=await payments.Select(p=>new {p.Provider,p.Status}).Distinct().ToListAsync(ct);
            var trace = new Trace(b.Id,b.Provider,companyName??"",b.Date,b.Amount,b.Status,b.Payment,b.ReviewBy,b.PayBy,invoice?.InvoiceNumber,invoice?.Status,
                attempts.Any(p=>p.Provider=="bank_transfer"&&p.Status=="pending"),attempts.Any(p=>p.Provider!="bank_transfer"&&p.Status=="pending"),
                attempts.Any(p=>p.Status=="succeeded")) { IsCompany=isCompany, IsSession=b.Session };
            var card=AdminCompanyBookingAssistant.Describe(trace,ar,DateTime.UtcNow);
            if(id.HasValue && PriceQuestion(request.Prompt))
            {
                string Jod(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
                var price = new List<AssistantFact> { new(T("Base price", "السعر الأساسي"), Jod(b.Base)) };
                if (b.Addons != 0) price.Add(new(T("Add-ons", "الإضافات"), Jod(b.Addons)));
                price.Add(new(T("Booking fee", "رسوم الحجز"), Jod(b.Fee)));
                if (b.Discount != 0) price.Add(new(T("Discount", "الخصم"), Jod(-b.Discount)));
                var remainder = b.Amount - (b.Base + b.Addons + b.Fee - b.Discount);
                if (remainder != 0) price.Add(new(T("Recorded adjustment", "فرق بالسجل"), Jod(remainder)));
                price.Add(new(T("Recorded booking total", "إجمالي الحجز المسجّل"), Jod(b.Amount)));
                reply.Message = T("Here is how the saved total for ", "هاي بنود الإجمالي المسجّل لـ") + card.Title + T(" was calculated.", ".");
                card = card with { Facts = price, Detail = T("The booking fee is charged to the customer. Provider commissions are deducted separately from the provider's share.", "رسوم الحجز على اللي دفع. عمولة مقدّم الخدمة بتنخصم من حصّته، وما بتنضاف مرة ثانية على الزبون.") };
            }
            else if(id.HasValue) reply.Message = T("Status: ", "الحالة: ")+card.Value+".";
            reply.Cards.Add(card);
        }
        return reply;
    }
}
