using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Common.Services;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Areas.Owners.Services;
using NEXUS_Masterpiece_Orange.Areas.Spaces.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class OwnerOperationsAssistant
{
    private const string Reference = @"(?<![\p{L}\d])(?:b|bk|booking|حجز)\s*[-–—#]?\s*(?<id>[0-9٠-٩۰-۹]{1,9})(?!\d)";
    internal static AssistantIntent? Match(AssistantRequest request)
    {
        var q = OwnerWorkspaceAssistant.Clean(request.Prompt).Replace("حجواز","حجوز",StringComparison.Ordinal);
        bool Has(string pattern) => Regex.IsMatch(q, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (Has(@"اكثر|اكتر|الاكثر|اعلى|اشهر|رائج|most|top|popular|highest") &&
            Has(@"خدم[ااةهت]|اضاف[ااةهت]|services?|add[ -]?ons|extras") &&
            !Has(@"كيف|how (?:do|can|to)"))
            return new("owner_service_demand", "recent", null);
        if (Has(@"خدم[ااةهت]|مرافق|اضاف[ااةهت]|amenities|services?|add[ -]?ons|extras") &&
            Has(@"بتقدم|بتوفر|بنقدم|بتشمل|يشمل|فيها|مساحت|تبعي|عندي|المتاح|my |offer|provid|included|available|facilities|my workspace") &&
            !Has(@"طلب|طلبات|tickets?|requests?|كيف|how (?:do|can|to)|اضيف|اضافة خدم"))
            return new("owner_service_catalog", "upcoming", null);
        var rateQuestion = Has(@"نسب[ةه]|بالمي[ةه]|بالمائ[ةه]|percent|rate");
        var shareQuestion = Has(@"حصتي|نصيبي|عمولت|عمول[ةه]|commission|my (?:cut|share)|بيضل.?لي|بضل.?لي|بصفي.?لي");
        var profitQuestion = Has(@"ربح|ارباح|رحي|دخل|earnings?|profit|take home");
        var platform = Has(@"منص[هة]|nexus|platform|marketplace");
        var deduction = Has(@"تاخ[ذد]|توخ[ذد]|باخ[ذد]|بتاخ[ذد]|بتوخ[ذد]|بتخصم|بخصم|اقتطاع|خصم|رسوم|عمول|حص[هة]|takes?|deduct|fees?|cuts?|commission");
        if (platform && (rateQuestion || deduction) && (rateQuestion || Has(@"كم+|قديش|قدش|شو|ايش|what|how much|why|ليش|مني|من حصت")))
            return new("owner_share", "recent", null);
        if (shareQuestion || rateQuestion && (profitQuestion || request.PreviousIntent is ("inventory" or "owner_summary" or "owner_financials" or "owner_booking_record" or "owner_share")))
            return new("owner_share", "recent", null);
        if (Has(Reference) || request.PreviousIntent == "owner_booking_record" &&
            Has(@"^(?:(?:طيب|طب|و)\s*)?(?:ليش|كيف يعني|why|and why|شو اعمل|what next).{0,35}$") &&
            !Has(@"مساح|تقييم|ارباح|دخل|سحب|review|earning|payout|workspace"))
            return new("owner_booking_record", "upcoming", null);
        if (Has(@"(?:اكتب|اكتبلي|صيغ|صياغة|مسودة|draft|write).{0,42}(?:رسالة|رد|وصف|message|reply|description)"))
            return Has(@"تقييم|review|rating") && Has(@"ضيف|عميل|زائر|guest|customer|visitor")
                ? new("owner_review_draft", "upcoming", null) : new("help", "upcoming", null);
        if (Has(@"(?:كيف|طريقة|how).{0,20}(?:اضيف|ازيد|زياده|زيادة|add|increase).{0,35}(?:غرف|مكتب|وحد|rooms?|desks?|units?)"))
            return new("owner_unit_guide", "upcoming", null);
        if (Has(@"كيف|طريقة|how (?:do|can|to)|where") && Has(@"سحب|اسحب|بسحب|withdraw|payout"))
            return new("guide", "upcoming", null, "payout");
        var followup = Has(@"^(?:طيب\s+)?(?:احكيلي(?:\s+انت)?|قلي(?:\s+انت)?|احكي انت|اشرحلي|وضحلي|tell me|you tell me|go ahead)[؟?.!\s]*$");
        if (followup && request.PreviousIntent is ("owner_summary" or "owner_today" or "inventory" or "owner_inventory_totals" or "owner_guidance"))
            return new("owner_summary", "upcoming", null);
        if (Has(@"(?:شو+|ايش|كيف|what.?s|how.?s).{0,12}(?:وضع|حالة|status|doing).{0,14}(?:مساحت|مساحات|workspace)|(?:ملخص|نظرة|overview|summary).{0,16}(?:مساحت|مساحات|my spaces|workspace)"))
            return new("owner_summary", "upcoming", null);
        if (Has(@"بتوسع|بتسع|بتساع|يتسع|السعة|سعتها|سعه|سعة|استيعاب|capacity|how many.*(?:fit|seat|hold)|people.*(?:fit|seat|hold)"))
            return new("owner_capacity", "upcoming", null);
        if (Has(@"غرف|meeting|room|ميتنج") &&
            Has(@"بوسع|بسع|تتسع|بتسع|كم.{0,14}كرسي|اكبر عدد|العدد الاقصي|عدد الاشخاص|سعه|capacity"))
            return new("owner_capacity", "upcoming", null);
        if(Has(@"(?:مساحاتي|مساحت|مساحات|my spaces|my workspaces)")&&Has(@"منشور|فعال|نشط|published|active")&&!Has(@"كيف|طريقة|how")) return new("owner_inventory_totals","upcoming",null,"published");
        var count = Has(@"كم+|قديش|قدش|كمية|عدد|how many|count|total");
        var procedure = Has(@"كيف|طريقة|من وين|وين بلاقي|how (?:do|can|to|should)|where");
        if (Has(@"تقييم|نجوم|reviews?|rating|feedback") && (!procedure || count))
            return new("owner_feedback", "recent", null);
        if (Has(@"حجز|حجوز|reservations?|bookings?") && count &&
            Has(@"ربحت|ربحي|ارباح|دخلي|net earnings|how much.*earn|revenue|profit"))
            return new("owner_combined", "recent", null);
        if (!procedure && Has(@"حجز|حجوز|reservations?|bookings?") && Has(@"مدفوع|paid") && !Has(@"غير مدفوع|مش مدفوع|unpaid|not paid"))
            return new("owner_booking_totals", "recent", null, "paid");
        if (Has(@"حجز|حجوز|reservations?|bookings?") && count)
            return new("owner_booking_totals", "recent", null);
        if (Has(@"(?:مساح|مكاتب|غرف|وحدات|workspaces?|rooms?|units?|desks?)") && count)
            return new("owner_inventory_totals", "upcoming", null);
        if (Has(@"ارباح|ربحت|دخل(?:ي|ت)?|رصيد|مستحق|سحب|بسحب|اسحب|طلعلي|earn(?:ed|ings?)|payouts?|balance|withdraw") &&
            (!procedure || count || Has(@"ليش|why|وضعي|status|وين وصل")))
            return new("owner_financials", "recent", null);
        if (!procedure && !count && Has(@"حجوزاتي|حجوزات مساحات|حجوزات عندي|الحجوزات اليوم|حجوزات اليوم|الحجوزات الجاي|حجوزات بكره|حجوزات بكرا|(?:عرض|اعرض|ورجي|جيب).{0,20}حجوزات|my (?:bookings|reservations)|(?:show|list).{0,20}(?:bookings|reservations)|(?:today|tomorrow|upcoming) (?:bookings|reservations)")&&!Has(@"الغي|كنسل|احجزلي|وافق|ارفض|cancel|approve|decline|book for"))
            return new("owner_booking_totals","recent",null,"list");
        if (!procedure && Has(@"حجوز|reservations?|bookings?") && Has(@"عندي|القادم|الجاي|بكرا|بكره|غدا|my |upcoming|tomorrow"))
            return new("bookings", "upcoming", null);
        return null;
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, PayoutService payouts, User account,
        AssistantRequest request, AssistantIntent intent, CancellationToken ct)
    {
        if (account.Role != "owner" || account.Status != "active") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        string Money(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        var spaces = db.Spaces.AsNoTracking().Where(s => s.OwnerId == account.Id);
        if (intent.Intent == "owner_summary") return await SummaryAsync(db, payouts, account, request, ct);
        if (intent.Intent == "owner_combined") return await BuildPlanAsync(db, payouts, account, request, ["bookings", "earnings"], ct);
        var bookings = db.Bookings.AsNoTracking().Where(b => spaces.Any(s => s.Id == b.SpaceId));
        var reply = new AssistantReply { Intent = intent.Intent, Kind = "account",
            Source = T("Your own NEXUS workspace records", "سجلات مساحاتك في NEXUS") };
        if (intent.Intent == "owner_booking_record")
        {
            var match = Regex.Match(OwnerWorkspaceAssistant.Clean(request.Prompt), Reference, RegexOptions.IgnoreCase);
            if (!match.Success)
                match = request.PreviousQuestions.Reverse().Select(q => Regex.Match(OwnerWorkspaceAssistant.Clean(q), Reference, RegexOptions.IgnoreCase))
                    .FirstOrDefault(m => m.Success) ?? match;
            var digits = string.Concat(match.Groups["id"].Value.Select(c => (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))));
            if (!int.TryParse(digits, out var id)) return Clarify(ar);
            var row = await (from b in bookings where b.Id == id join s in spaces on b.SpaceId equals s.Id
                             select new { b.Id, s.Name, b.Status, b.PaymentStatus, b.BookingDate, b.StartTime, b.EndTime, b.People, b.Payer, b.PayBy })
                .SingleOrDefaultAsync(ct);
            if (row is null) { reply.Message = T("I couldn't find this reference in your workspace bookings.", "ما لقيت هالرقم بحجوزات مساحاتك."); return reply; }
            var status = row.Status switch {
                "pending" => T("Needs review", "بانتظار المراجعة"),
                "approved" when row.PaymentStatus != "paid" && row.PayBy <= DateTime.UtcNow => T("Payment deadline passed", "انتهت مهلة الدفع"),
                "approved" => T("Approved", "تمت الموافقة"),
                "confirmed" => T("Confirmed", "مؤكّد"),
                "completed" => T("Completed", "مكتمل"),
                "cancelled" => T("Cancelled", "ملغي"),
                "declined" => T("Declined", "مرفوض"),
                "expired" => T("Expired", "منتهي"),
                _ => T("Status not recognized", "الحالة غير معروفة")
            };
            var payment = row.PaymentStatus switch {
                "paid" => T("Paid", "مدفوع"), "unpaid" => T("Not paid", "غير مدفوع"),
                "invoiced" => T("Invoice issued", "صدرت فاتورة"), "refunded" => T("Refunded", "مسترد"),
                _ => T("Not confirmed", "غير مؤكّد")
            };
            reply.Message = T($"Booking B-{id} is {status}.", $"الحجز B-{id}: {status}.");
            if (row.Status == "approved" && row.PaymentStatus != "paid" && row.PayBy > DateTime.UtcNow)
                reply.Message += T(" Next step is payment by the customer; no second owner approval is needed.", " الخطوة الجاية الدفع من العميل، وما بدّه موافقة ثانية منك.");
            else if (row.Status == "pending")
                reply.Message += T(" Review the booking and its current deadline before deciding.", " راجع التفاصيل والمهلة قبل ما تاخذ قرار.");
            reply.Cards.Add(new(row.Name, row.BookingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                + (row.StartTime.HasValue ? $" · {row.StartTime:HH:mm}–{row.EndTime:HH:mm}" : ""), payment,
                new(T("Open booking", "فتح الحجز"), "/Owners/Bookings/Details/" + id))
                { Facts = [new(T("Booked by", "نوع الحجز"), row.Payer == "company" ? T("Company", "شركة") : T("Member", "عضو")),
                    new(T("Guests", "عدد الأشخاص"), row.People?.ToString(CultureInfo.InvariantCulture) ?? T("Not recorded", "مش مسجّل"))] });
            return reply;
        }

        if (intent.Intent == "owner_capacity")
        {
            var q = OwnerWorkspaceAssistant.Clean(request.Prompt).Replace("حجواز","حجوز",StringComparison.Ordinal);
            var types = Regex.IsMatch(q, @"اجتماع|meeting|team rooms?") ? new[] { "team" } :
                Regex.IsMatch(q, @"غرف.{0,8}خاص|private rooms?") ? new[] { "private" } :
                Regex.IsMatch(q, @"غرف|rooms?") ? new[] { "private", "team" } :
                Regex.IsMatch(q, @"مكاتب|مكتب|desks?") ? new[] { "desk" } : new[] { "desk", "private", "team" };
            var units = await (from u in db.Units.AsNoTracking() join s in spaces on u.SpaceId equals s.Id
                where !u.IsBlocked && types.Contains(u.UnitType)
                orderby u.Capacity descending, u.Id
                select new { u.Code, u.Name, u.Capacity, u.UnitType, Workspace = s.Name }).ToListAsync(ct);
            var words = Regex.Matches(q, @"[\p{L}\p{N}]+(?:[-–][\p{L}\p{N}]+)+").Select(m => m.Value).ToArray();
            var byCode = words.Length > 0;
            if (byCode) units = units.Where(u => words.Contains(OwnerWorkspaceAssistant.Clean(u.Code))).ToList();
            else if (units.Any(u => !string.IsNullOrWhiteSpace(u.Workspace) && q.Contains(OwnerWorkspaceAssistant.Clean(u.Workspace))))
                units = units.Where(u => q.Contains(OwnerWorkspaceAssistant.Clean(u.Workspace))).ToList();
            if (units.Count == 0)
            {
                reply.Message = T("No matching working unit was found in your spaces.", "ما لقيت وحدة شغّالة مطابقة بمساحاتك.");
                return reply;
            }
            var biggest = units[0];
            reply.Message = units.Count == 1
                ? T($"{biggest.Name ?? biggest.Code} has a configured capacity of {biggest.Capacity} people.",
                    $"{biggest.Name ?? biggest.Code} بتسع {biggest.Capacity} أشخاص حسب السعة المسجّلة.")
                : T($"The largest matching unit fits {biggest.Capacity} people; here are the saved capacities of the largest units.",
                    $"أكبر وحدة مطابقة بتسع {biggest.Capacity} أشخاص. هاي سعة أكبر الوحدات المسجّلة:");
            reply.Cards.Add(new(T("Capacity per unit", "السعة لكل وحدة"), T("Saved capacity, not availability for a date or combined occupancy.", "هاي السعة المسجّلة لكل وحدة، مش التوفّر بموعد ولا سعة كل المساحة مجتمعة."), null, null)
                { Facts = units.Take(5).Select(u => new AssistantFact($"{u.Name ?? u.Code} · {u.Workspace}", u.Capacity.ToString(CultureInfo.InvariantCulture))).ToList() });
            return reply;
        }

        if (intent.Intent == "owner_inventory_totals")
        {
            var published = new WorkspaceDirectoryService(db).Active;
            var total = await spaces.CountAsync(ct);
            var live = await spaces.CountAsync(s => published.Any(a => a.Id == s.Id), ct);
            var units = await db.Units.AsNoTracking().Where(u => spaces.Any(s => s.Id == u.SpaceId))
                .GroupBy(u => new { u.UnitType, u.IsBlocked }).Select(g => new { g.Key.UnitType, g.Key.IsBlocked, Count = g.Count() }).ToListAsync(ct);
            reply.Message = T($"You have {total} workspaces, of which {live} are published.", $"عندك {total} مساحة، منهم {live} منشورة.");
            if(intent.Query=="published")
            {
                foreach(var sp in await spaces.Where(s=>published.Any(a=>a.Id==s.Id)).OrderBy(s=>s.Id).Take(12).Select(s=>new{s.Id,s.Name,s.City}).ToListAsync(ct))
                    reply.Cards.Add(new(sp.Name,sp.City,T("Published","منشورة"),new(T("My workspaces","مساحاتي"),"/Owners/Inventory")));
                reply.Actions.Add(new(T("My workspaces","مساحاتي"),"/Owners/Inventory")); return reply;
            }
            reply.Cards.Add(new(T("Configured units", "الوحدات المسجّلة"), T("These are inventory counts, not free slots for a particular time.", "هاي أعداد الوحدات، مش توفرها بوقت معيّن."), units.Sum(x=>x.Count).ToString(), null)
                { Facts = [new(T("Desks", "مكاتب"), units.Where(x=>x.UnitType == "desk").Sum(x=>x.Count).ToString()),
                    new(T("Rooms", "غرف"), units.Where(x=>x.UnitType is "private" or "team").Sum(x=>x.Count).ToString()),
                    new(T("Blocked units", "وحدات موقوفة"), units.Where(x=>x.IsBlocked).Sum(x=>x.Count).ToString())] });
            reply.Actions.Add(new(T("My workspaces", "مساحاتي"), "/Owners/Inventory"));
            return reply;
        }
        if (intent.Intent == "owner_feedback")
        {
            var stats = await (from r in SpaceReviewQuery.Eligible(db, BookingTime.JordanNow).AsNoTracking()
                               join b in bookings on r.BookingId equals b.Id
                               group r by 1 into g select new { Count = g.Count(), Average = g.Average(x => (decimal)x.Rating) }).SingleOrDefaultAsync(ct);
            reply.Message = stats is null ? T("No eligible workspace reviews yet.", "لسّا ما عندك تقييمات مؤهلة لمساحاتك.")
                : T($"Your spaces have {stats.Count} reviews, averaging {stats.Average:0.0} out of 5.", $"لمساحاتك {stats.Count} تقييم، ومتوسطها {stats.Average:0.0} من 5.");
            reply.Actions.Add(new(T("Read reviews", "قراءة التقييمات"), "/Owners/Feedback"));
            return reply;
        }
        var today = BookingTime.JordanNow.Date;
        var range = AdminRevenueAssistant.Period(request.Prompt, today);
        var from = DateOnly.FromDateTime(range.From);
        var through = DateOnly.FromDateTime(range.Through);
        string Dates() => $"{from:yyyy-MM-dd} — {through:yyyy-MM-dd}";
        if (intent.Intent == "owner_booking_totals")
        {
            var text = OwnerWorkspaceAssistant.Clean(request.Prompt);
            var tomorrow = Regex.IsMatch(text, @"بكرا|بكره|غدا|tomorrow");
            var paidOnly = intent.Query == "paid" || Regex.IsMatch(text, @"مدفوع|paid", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, @"غير مدفوع|مش مدفوع|unpaid|not paid", RegexOptions.IgnoreCase);
            var allTime = Regex.IsMatch(text, @"كل (?:الوقت|الفترات|الحجوزات|حجوزاتي)|من اول|من البداية|all time|all bookings|all reservations") || intent.Query=="list"&&!Regex.IsMatch(text,@"اليوم|امس|مبارح|امبارح|بكرا|بكره|غدا|اسبوع|شهر|ايام|الجاي|القادم|today|yesterday|tomorrow|week|month|upcoming|[0-9٠-٩]") ||
                paidOnly && !Regex.IsMatch(text, @"اليوم|امس|مبارح|بكرا|بكره|غدا|اسبوع|شهر|ايام|this|last|today|yesterday|tomorrow|week|month|days?|[0-9]{4}-[0-9]{2}");
            var upcoming = Regex.IsMatch(text, @"الجاي[ةه]?|القادم|upcoming") && !Regex.IsMatch(text, @"اسبوع|شهر|week|month");
            if (tomorrow) from = through = DateOnly.FromDateTime(today.AddDays(1));
            var source = allTime ? bookings : upcoming ? bookings.Where(b => b.BookingDate >= DateOnly.FromDateTime(today))
                : bookings.Where(b => b.BookingDate >= from && b.BookingDate <= through);
            if(intent.Query=="list")
            {
                var includeHistory=allTime || Regex.IsMatch(text,@"ملغي|مرفوض|منتهي|expired|cancelled|declined");
                var listed=includeHistory?source:source.Where(b=>b.Status!="cancelled"&&b.Status!="declined"&&b.Status!="expired");
                var n=await listed.CountAsync(ct);
                var rows=await (from b in listed join s in spaces on b.SpaceId equals s.Id orderby b.BookingDate,b.StartTime,b.Id
                    select new {b.Id,s.Name,b.BookingDate,b.StartTime,b.EndTime,b.Status,b.PaymentStatus,b.PayBy,b.Payer,b.People}).Take(8).ToListAsync(ct);
                var label=allTime?T("all dates","كل التواريخ"):upcoming?T("today onward","من اليوم وطالع"):Dates();
                reply.Message=n==0?T($"No bookings for {label}.",$"ما في حجوزات لمساحاتك بالفترة: {label}.")
                    :T($"Your workspaces have {n} booking(s) for {label}. Here are their details.",$"عندك {n} حجز لمساحاتك بالفترة: {label}. هاي تفاصيلهم.");
                if(n>8)reply.Message+=T(" Showing the first eight."," بعرض أول ثمانية.");
                foreach(var b in rows)
                {
                    var status=b.Status switch{"pending"=>T("Needs review","بانتظار المراجعة"),"approved" when b.PaymentStatus!="paid"&&b.PayBy<=DateTime.UtcNow=>T("Payment deadline passed","انتهت مهلة الدفع"),"approved"=>T("Approved, awaiting payment","موافق عليه، بانتظار الدفع"),"confirmed"=>T("Confirmed","مؤكد"),"completed"=>T("Completed","مكتمل"),"cancelled"=>T("Cancelled","ملغي"),"declined"=>T("Declined","مرفوض"),"expired"=>T("Expired","منتهي"),_=>T("Unknown","غير معروف")};
                    var payment=b.PaymentStatus switch{"paid"=>T("Paid","مدفوع"),"unpaid"=>T("Unpaid","غير مدفوع"),"invoiced"=>T("Invoice issued","فاتورة غير مدفوعة"),"refunded"=>T("Refunded","مسترد"),_=>T("Unverified","غير مؤكد")};
                    reply.Cards.Add(new($"B-{b.Id} · {b.Name}",$"{b.BookingDate:yyyy-MM-dd} · "+(b.StartTime.HasValue?$"{b.StartTime:HH:mm}–{b.EndTime:HH:mm}":T("Full day","يوم كامل")),status,new(T("Booking details","تفاصيل الحجز"),"/Owners/Bookings/Details/"+b.Id)){Facts=[new(T("Payment","الدفع"),payment),new(T("Booked by","نوع الحجز"),b.Payer=="company"?T("Company","شركة"):T("Member","مستخدم")),new(T("People","عدد الأشخاص"),b.People?.ToString(CultureInfo.InvariantCulture)??"—")]});
                }
                reply.Actions.Add(new(T("All bookings","عرض الحجوزات"),"/Owners/Bookings"));
                return reply;
            }
            if (paidOnly)
            {
                var paid = source.Where(b => b.PaymentStatus == "paid" && b.Status != "cancelled" && b.Status != "expired" && b.Status != "declined");
                var paidCount = await paid.CountAsync(ct);
                await AssistantBookingCounts.AddDatesAsync(reply, paid.Select(b => new AssistantBookingCounts.Item { Id=b.Id, Session=false, Date=b.BookingDate, Time=b.StartTime, Status=b.Status, Payment=b.PaymentStatus }), account.Role, ar, ct);
                reply.Message = T($"Your workspaces have {paidCount} paid bookings in the requested period.", $"لمساحاتك {paidCount} حجز مدفوع بالفترة المطلوبة.") + (paidCount > 8 ? T(" Showing the first eight."," بعرض أول ثمانية.") : "");
                reply.Actions.Add(new(T("View bookings","عرض الحجوزات"),"/Owners/Bookings"));
                return reply;
            }
            if (request.CountDates)
            {
                await AssistantBookingCounts.AddDatesAsync(reply, source.Where(b=>b.Status!="cancelled" && b.Status!="expired" && b.Status!="declined")
                    .Select(b=>new AssistantBookingCounts.Item { Id=b.Id, Session=false, Date=b.BookingDate, Time=b.StartTime, Status=b.Status, Payment=b.PaymentStatus }), account.Role, ar, ct);
                return reply;
            }
            var counts = await source.GroupBy(b => new { b.Status, b.PaymentStatus }).Select(g => new { g.Key.Status, g.Key.PaymentStatus, Count = g.Count() }).ToListAsync(ct);
            var active = counts.Where(x => x.Status != "cancelled" && x.Status != "expired" && x.Status != "declined").ToList();
            reply.Message = T($"Your workspaces have {active.Sum(x=>x.Count)} bookings excluding cancellations, declines and expiries.", $"لمساحاتك {active.Sum(x=>x.Count)} حجز، بدون الملغية والمرفوضة والمنتهية.");
            reply.Cards.Add(new(T("By workspace visit date (Amman)", "حسب تاريخ زيارة المساحة بتوقيت عمّان"),
                allTime ? T("All dates", "كل التواريخ") : upcoming ? T("Today onward", "من اليوم وطالع") : Dates(), null, null)
                { Facts = [new(T("Paid", "مدفوعة"), active.Where(x=>x.PaymentStatus=="paid").Sum(x=>x.Count).ToString()),
                    new(T("Pending review status", "بحالة بانتظار المراجعة"), active.Where(x=>x.Status=="pending").Sum(x=>x.Count).ToString()),
                    new(T("Cancelled", "ملغية"), counts.Where(x=>x.Status=="cancelled").Sum(x=>x.Count).ToString())] });
            reply.Actions.Add(new(T("View bookings", "عرض الحجوزات"), "/Owners/Bookings"));
            return reply;
        }
        if (intent.Intent != "owner_financials") return Clarify(ar);
        var totals = await payouts.GetMineAsync(account.Id, "owner", ct);
        reply.Message = T($"Available to request: {Money(totals.Available)}. Upcoming, not yet withdrawable: {Money(totals.Upcoming)}.",
            $"المتاح تطلب سحبه: {Money(totals.Available)}. والأرباح القادمة اللي لسا ما بتقدر تسحبها: {Money(totals.Upcoming)}.");
        var timed = Regex.IsMatch(OwnerWorkspaceAssistant.Clean(request.Prompt), @"اسبوع|شهر|اليوم|امبارح|مبارح|امس|ايام|days?|week|month|today|yesterday");
        var lifetime = !timed && Regex.IsMatch(OwnerWorkspaceAssistant.Clean(request.Prompt), @"earned|so far|all time|total earnings|من البدايه|من اول|لحد هسا|لحد الان|كل ارباح|اجمالي الارباح|ارباحي|كم ربحت|my earnings",RegexOptions.IgnoreCase);
        if(lifetime)
        {
            var earned=totals.Items.Where(i=>i.Status=="completed").Sum(i=>i.Net);
            reply.Message=T($"Your net earnings from all completed services: {Money(earned)}. Available to request: {Money(totals.Available)}. Upcoming, not yet withdrawable: {Money(totals.Upcoming)}.",
                $"صافي أرباحك من كل الخدمات المكتملة: {Money(earned)}. المتاح للسحب: {Money(totals.Available)}. والأرباح القادمة غير القابلة للسحب حالياً: {Money(totals.Upcoming)}.");
        }
        if (timed)
        {
            var completed = totals.Items.Where(i => i.Status == "completed" && DateOnly.TryParseExact(i.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && date >= from && date <= through).ToArray();
            reply.Message = T($"Your net from completed services in this period was {Money(completed.Sum(i=>i.Net))}. Available now: {Money(totals.Available)}.",
                $"صافي حصتك من الخدمات المكتملة بهاي الفترة: {Money(completed.Sum(i=>i.Net))}. المتاح للسحب حالياً: {Money(totals.Available)}.");
            reply.Cards.Add(new(T("By service date (Amman), not by transfer date", "حسب تاريخ الخدمة بعمّان، مش تاريخ التحويل"), Dates(), null, null));
        }
        reply.Cards.Add(new(T("Payouts", "طلبات السحب"), T("Amounts already requested are not part of the available balance.", "المبالغ المطلوبة للسحب ما بتدخل بالرصيد المتاح."), null, null)
            { Facts = [new(T("Requests in progress", "طلبات قيد المعالجة"), Money(totals.Requested)), new(T("Marked paid", "مسجّلة كمدفوعة"), Money(totals.Paid))] });
        reply.Actions.Add(new(T("Open financials", "فتح المالية"), "/Owners/Financials"));
        return reply;
    }


    internal static readonly string[] DataTopics = ["summary", "publication", "capacity", "inventory", "bookings", "earnings", "share", "feedback", "decisions", "services", "catalog", "demand", "visits"];

    internal static async Task<AssistantReply> BuildPlanAsync(NexusDbContext db, PayoutService payouts, User account,
        AssistantRequest request, IEnumerable<string> topics, CancellationToken ct)
    {
        if (account.Role != "owner" || account.Status != "active") throw new UnauthorizedAccessException();
        var selected = topics.Where(DataTopics.Contains).Distinct().Take(3).ToArray();
        if (selected.Length == 0) return Clarify(request.Language == "ar");
        var replies = new List<AssistantReply>();
        foreach (var topic in selected)
        {
            replies.Add(topic switch {
                "summary" => await SummaryAsync(db, payouts, account, request, ct),
                "publication" => await OwnerWorkspaceAssistant.BuildAsync(db, account, request, ct),
                "share" => await ShareAsync(db, payouts, account, request, ct),
                "catalog" => await CatalogAsync(db, account, request, ct),
                "demand" => await ServiceDemandAsync(db, account, request, ct),
                "decisions" or "services" or "visits" => await OwnerTodayAssistant.BuildAsync(db, account, request, new("owner_today", "upcoming", null, topic), ct),
                _ => await BuildAsync(db, payouts, account, request, new(topic switch {
                    "bookings" => "owner_booking_totals", "earnings" => "owner_financials", "feedback" => "owner_feedback",
                    "capacity" => "owner_capacity", _ => "owner_inventory_totals"
                }, "recent", null), ct)
            });
        }
        if (replies.Count == 1) return replies[0];
        return new AssistantReply { Intent = "owner_combined", Kind = "account",
            Source = request.Language == "ar" ? "سجلات مساحاتك في NEXUS" : "Your NEXUS workspace records",
            Message = string.Join("\n\n", replies.Select(r => r.Message)),
            Cards = replies.SelectMany(r => r.Cards).Take(6).ToList(),
            Actions = replies.SelectMany(r => r.Actions).DistinctBy(a => a.Url).Take(3).ToList()
        };
    }




    internal static async Task<AssistantReply> ServiceDemandAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "owner" || account.Status != "active") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var q = OwnerWorkspaceAssistant.Clean(request.Prompt).Replace("حجواز","حجوز",StringComparison.Ordinal);
        var localToday = BookingTime.JordanNow.Date;
        var dated = Regex.IsMatch(q, @"اسبوع|شهر|اليوم|امبارح|مبارح|امس|ايام|days?|week|month|today|yesterday");
        var period = dated ? AdminRevenueAssistant.Period(request.Prompt, localToday)
            : new AdminRevenueAssistant.RevenuePeriod(localToday.AddDays(-29), localToday, 30);
        var start = TimeZoneInfo.ConvertTimeToUtc(period.From, BookingTime.Jordan);
        var end = TimeZoneInfo.ConvertTimeToUtc(period.Through.AddDays(1), BookingTime.Jordan);
        var mine = db.Spaces.AsNoTracking().Where(s => s.OwnerId == account.Id);
        var spaces = await mine.Select(s=>new { s.Id, s.Name }).ToListAsync(ct);
        var named = spaces.Where(s => !string.IsNullOrWhiteSpace(s.Name) && q.Contains(OwnerWorkspaceAssistant.Clean(s.Name))).ToList();
        if (named.Count == 1) { var spaceId = named[0].Id; mine = mine.Where(s => s.Id == spaceId); }
        var scope = named.Count == 1 ? named[0].Name : T("Your workspaces", "مساحاتك");
        var date = $"{period.From:yyyy-MM-dd} — {period.Through:yyyy-MM-dd}";
        var reply = new AssistantReply { Intent = "owner_service_demand", Kind = "account",
            Source = T("Saved NEXUS bookings and desk service requests · Amman time", "الحجوزات وطلبات المكاتب المسجّلة بتوقيت عمّان"),
            Message = T($"Service demand for {scope}, {date}.", $"أكثر الخدمات طلبًا في {scope}، من {period.From:yyyy-MM-dd} إلى {period.Through:yyyy-MM-dd}.") };
        if (spaces.Count == 0) { reply.Message = T("You don't have a saved workspace yet.", "ما عندك مساحة مسجّلة لسا."); return reply; }
        var bookings = db.Bookings.AsNoTracking().Where(b => mine.Any(s => s.Id == b.SpaceId) &&
            b.PaymentStatus == "paid" && (b.Status == "confirmed" || b.Status == "completed"));
        bool deskOnly = Regex.IsMatch(q, @"خدمات?\s+المكاتب|خدمات?\s+المكتب|desk services?");
        bool extrasOnly = !deskOnly && Regex.IsMatch(q, @"اضاف[اةت]|add[ -]?ons|extras");
        if (!deskOnly)
        {
            var addonHits = from item in db.BookingServices.AsNoTracking()
                join b in bookings on item.BookingId equals b.Id
                join svc in db.Services.AsNoTracking() on item.ServiceId equals svc.Id
                where b.PaidAt >= start && b.PaidAt < end && svc.Kind == "addon" && svc.Code != WorkspaceBookingRules.ComplimentaryWaterCode
                select new { b.Id, ServiceId = svc.Id, svc.Name };
            var addons = await addonHits.Distinct().GroupBy(x => new {x.ServiceId, x.Name})
                .Select(g => new {g.Key.Name, Count = g.Count()}).OrderByDescending(x=>x.Count).ThenBy(x=>x.Name).ToListAsync(ct);
            Add(T("Optional booking add-ons", "إضافات الحجوزات الاختيارية"),
                T("Number of paid bookings that selected the add-on; complimentary water is not counted.", "عدد الحجوزات المدفوعة اللي اختارت الإضافة. المي المجانية مش محسوبة."),
                addons.Select(x=>(x.Name,x.Count)).ToArray(), T("No recorded selections during this period.", "ما في إضافات اختاروها بهاي الفترة."));
        }
        if (!extrasOnly)
        {
            var desk = await (from entry in db.ServiceRequests.AsNoTracking()
                join b in bookings on entry.BookingId equals b.Id
                join unit in db.Units.AsNoTracking() on entry.UnitId equals unit.Id
                join svc in db.Services.AsNoTracking() on entry.ServiceId equals svc.Id
                where entry.CreatedAt >= start && entry.CreatedAt < end && unit.SpaceId == b.SpaceId &&
                      svc.Kind == "desk_service" && (entry.Status == "open" || entry.Status == "progress" || entry.Status == "done") &&
                      db.BookingUnits.Any(x => x.BookingId == b.Id && x.UnitId == unit.Id)
                group entry by new { svc.Id, svc.Name } into g
                select new { g.Key.Name, Count = g.Count() }).OrderByDescending(x=>x.Count).ThenBy(x=>x.Name).ToListAsync(ct);
            Add(T("Desk service requests", "طلبات خدمة المكاتب"),
                T("Counted by when the guest requested the service.", "عدد الطلبات حسب وقت ما طلبها الزائر."),
                desk.Select(x=>(x.Name,x.Count)).ToArray(), T("No recorded requests during this period.", "ما في طلبات خدمات مكاتب مسجّلة بهاي الفترة."));
        }
        return reply;

        void Add(string title, string detail, (string Name, int Count)[] ranked, string empty)
        {
            if (ranked.Length == 0) { reply.Cards.Add(new(title,empty,null,null)); return; }
            var leaders = ranked.Where(r=>r.Count == ranked[0].Count).ToArray();
            var result = string.Join(ar ? "، " : ", ", leaders.Take(6).Select(r=>r.Name));
            if (leaders.Length > 6) result += T($" and {leaders.Length-6} more", $" وكمان {leaders.Length-6}");
            var headline = leaders.Length == 1 ? T($"Most requested: {result}.", $"الأكثر طلبًا: {result}.")
                : T($"Tied for most requested: {result}.", $"تعادل بالأكثر طلبًا: {result}.");
            reply.Cards.Add(new(title, headline + " " + detail, null, null)
                { Facts = ranked.Take(Math.Max(5, Math.Min(6, leaders.Length))).Select(r => new AssistantFact(r.Name, r.Count.ToString(CultureInfo.InvariantCulture))).ToList() });
        }
    }


    internal static async Task<AssistantReply> CatalogAsync(NexusDbContext db, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "owner" || account.Status != "active") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var own = db.Spaces.AsNoTracking().Where(s => s.OwnerId == account.Id);
        var spaces = await own.OrderBy(s => s.Name).ThenBy(s => s.Id).Select(s => new { s.Id, s.Name }).ToListAsync(ct);
        var reply = new AssistantReply { Intent = "owner_service_catalog", Kind = "account",
            Source = T("Saved workspace amenities and booking price rules", "مرافق وخدمات مساحاتك المسجّلة وقواعد الحجز") };
        if (spaces.Count == 0)
        {
            reply.Message = T("You don't have a workspace on this account yet.", "ما عندك مساحة مسجّلة عهالحساب لسا.");
            return reply;
        }
        var prompt = OwnerWorkspaceAssistant.Clean(request.Prompt);
        var byName = spaces.Where(s => !string.IsNullOrWhiteSpace(s.Name) && prompt.Contains(OwnerWorkspaceAssistant.Clean(s.Name))).ToList();
        var selection = (byName.Count > 0 ? byName : spaces).Take(3).ToList();
        var ids = selection.Select(s => s.Id).ToArray();
        var addons = await (from link in db.SpaceServices.AsNoTracking()
            join space in own on link.SpaceId equals space.Id
            join service in db.Services.AsNoTracking() on link.ServiceId equals service.Id
            where ids.Contains(link.SpaceId) && service.Kind == "addon" && service.Code != WorkspaceBookingRules.ComplimentaryWaterCode
            orderby service.Name select new { link.SpaceId, service.Name, service.Code, link.Price }).ToListAsync(ct);
        var amenities = await (from link in db.SpaceAmenities.AsNoTracking()
            join space in own on link.SpaceId equals space.Id
            join amenity in db.Amenities.AsNoTracking() on link.AmenityId equals amenity.Id
            where ids.Contains(link.SpaceId) orderby amenity.Label select new { link.SpaceId, amenity.Label }).ToListAsync(ct);
        var hasWater = await db.Services.AsNoTracking().AnyAsync(s => s.Code == WorkspaceBookingRules.ComplimentaryWaterCode, ct);
        reply.Message = selection.Count == 1
            ? T($"Here is what’s recorded for {selection[0].Name}.", $"هاي الخدمات والمرافق المسجّلة لـ {selection[0].Name}.")
            : T("Here are the saved services for your workspaces, listed separately.", "هاي الخدمات المسجّلة، مرتّبة حسب كل مساحة.");
        if ((byName.Count > 0 ? byName.Count : spaces.Count) > selection.Count)
            reply.Message += T(" Showing the first three; name a workspace to see its own list.", " عرضت أول ثلاث مساحات؛ اكتب اسم مساحة إذا بدك تفاصيلها لحالها.");
        foreach (var space in selection)
        {
            var facts = new List<AssistantFact>();
            if (hasWater) facts.Add(new(T("Bottled water", "مي معبّأة"), T("Included with every new booking", "مجانية مع كل حجز جديد")));
            var listed = addons.Where(a => a.SpaceId == space.Id).ToArray();
            if (listed.Length == 0) facts.Add(new(T("Optional add-ons", "الإضافات الاختيارية"), T("None configured", "ما في إضافات مفعّلة")));
            else foreach (var item in listed.Take(10))
                facts.Add(new(item.Name, item.Price == 0 ? T("Free when selected", "مجانية عند اختيارها")
                    : item.Price.ToString("0.00", CultureInfo.InvariantCulture) + " JOD"));
            var facilities = amenities.Where(a => a.SpaceId == space.Id).Select(a => a.Label).ToArray();
            if (facilities.Length > 0) facts.Add(new(T("Workspace amenities", "مرافق المساحة"), string.Join(ar ? "، " : ", ", facilities.Take(12))));
            var detail = listed.Length > 10 || facilities.Length > 12 ? T("Showing a preview of the saved list.", "هاي معاينة للقائمة المسجّلة.") : "";
            reply.Cards.Add(new(space.Name, detail, null, new(T("Manage workspace", "إدارة المساحة"), "/Owners/Inventory?space=" + space.Id)) { Facts = facts });
        }
        return reply;
    }


    internal static async Task<AssistantReply> ShareAsync(NexusDbContext db, PayoutService payouts, User account, AssistantRequest request, CancellationToken ct)
    {
        if (account.Role != "owner" || account.Status != "active") throw new UnauthorizedAccessException();
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        string Pct(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        string Money(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        var reply = new AssistantReply { Intent = "owner_share", Kind = "account" };
        var reference = Regex.Match(OwnerWorkspaceAssistant.Clean(request.Prompt), Reference, RegexOptions.IgnoreCase);
        if (!reference.Success && request.PreviousIntent is ("owner_booking_record" or "owner_share"))
            reference = request.PreviousQuestions.Reverse().Select(q => Regex.Match(OwnerWorkspaceAssistant.Clean(q), Reference, RegexOptions.IgnoreCase))
                .FirstOrDefault(m => m.Success) ?? reference;
        var digits = string.Concat(reference.Groups["id"].Value.Select(c => (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))));
        if (int.TryParse(digits, out var id))
        {
            var row = await (from b in db.Bookings.AsNoTracking()
                join s in db.Spaces.AsNoTracking().Where(s => s.OwnerId == account.Id) on b.SpaceId equals s.Id
                where b.Id == id
                select new { b.BaseFee, b.AddonsFee, b.OwnerCommission, b.ServiceFee, b.PaymentStatus, b.Status, b.TotalFee }).SingleOrDefaultAsync(ct);
            if (row is null)
            {
                reply.Message = T("I couldn't find that reference in your workspace bookings.", "ما لقيت هالرقم بحجوزات مساحاتك.");
                return reply;
            }
            var totals = await payouts.GetMineAsync(account.Id, "owner", ct);
            var item = totals.Items.SingleOrDefault(i => i.Id == "booking-" + id);
            var savedRate = row.BaseFee > 0 ? Pct(100m * row.OwnerCommission / row.BaseFee) : T("No base price", "ما في سعر أساسي");
            reply.Source = T("Saved booking price and your earnings ledger", "سعر الحجز المسجّل وسجل أرباحك");
            reply.Message = item is null
                ? T($"No owner earnings are recorded for booking B-{id} at this stage.", $"لسّا ما في حصة مسجّلة بالايرادات للحجز B-{id} بهاي المرحلة.")
                : T($"Your recorded share for B-{id} is {Money(item.Net)}. " + (item.Status == "confirmed" ? "It isn't available to withdraw yet." : "It is included in completed earnings."),
                    $"حصتك المسجّلة من B-{id} هي {Money(item.Net)}. " + (item.Status == "confirmed" ? "لسّا مش متاحة للسحب." : "محسوبة ضمن أرباح الخدمات المكتملة."));
            reply.Cards.Add(new(T("Original booking breakdown", "تفاصيل سعر الحجز الأصلي"),
                row.Status == "cancelled" ? T("Retained cancellation earnings, if any, are shown above; these are the original price components.","الحصة من رسوم الإلغاء إن وُجدت مبيّنة فوق؛ هاي الأرقام تخص السعر الأصلي.") : "",
                null, new(T("Booking details", "تفاصيل الحجز"), "/Owners/Bookings/Details/" + id))
                { Facts = [new(T("Base price", "السعر الأساسي"), Money(row.BaseFee)),
                    new(T("Paid extras in price", "الإضافات المسعّرة"), Money(row.AddonsFee)),
                    new(T("Platform commission on base", "عمولة المنصة من الأساسي"), Money(row.OwnerCommission) + " · " + savedRate),
                    new(T("Separate customer fee", "رسوم العميل المنفصلة"), Money(row.ServiceFee))] });
            return reply;
        }

        var rates = await WorkspaceBookingRules.RatesAsync(db, ct);
        var owner = Pct(100m - rates.OwnerCommission);
        reply.Source = T("Current workspace booking rates", "إعدادات رسوم حجز المساحات الحالية");
        reply.Message = T($"You keep {owner} of the base workspace price before any owner-funded discounts. NEXUS takes {Pct(rates.OwnerCommission)} from the base price. Paid extras are added to your share and are not charged this commission.",
            $"إلك {owner} من سعر الحجز الأساسي قبل أي خصم بتتحمّله إنت، وNEXUS بتاخذ {Pct(rates.OwnerCommission)} من الأساسي. الإضافات المدفوعة بتنضاف لحصتك وما بتنخصم منها هاي العمولة.");
        reply.Cards.Add(new(T("Separate fee on the customer", "رسوم العميل منفصلة"),
            T("This fee is added for members and companies on the base price plus paid extras; it is not deducted from your share. Older bookings use their saved prices.",
                "بتنضاف على العضو أو الشركة من السعر الأساسي مع الإضافات المدفوعة، ومش خصم من حصتك. الحجوزات القديمة بتضلّ على أرقامها المسجّلة."),
            Pct(rates.UserFee), null));
        reply.Suggestions = ar ? ["قديش حصتي من حجز B-1؟"] : ["What is my share from booking B-1?"];
        return reply;
    }


    private static async Task<AssistantReply> SummaryAsync(NexusDbContext db, PayoutService payouts, User account, AssistantRequest request, CancellationToken ct)
    {
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var inventory = await BuildAsync(db, payouts, account, request, new("owner_inventory_totals", "upcoming", null), ct);
        var page = await new OwnerTodayOverviewService(db).LoadAsync(account.Id, ct);
        return new() { Intent = "owner_summary", Kind = "account",
            Source = T("Your NEXUS workspace records · Amman time", "سجلات مساحاتك بتوقيت عمّان"),
            Message = inventory.Message + " " + T($"Today: {page.VisitCount} paid confirmed visits, {page.DecisionCount} bookings need review, and {page.ServiceCount} desk service requests to handle.",
                $"اليوم عندك {page.VisitCount} زيارة مدفوعة ومؤكدة، و{page.DecisionCount} حجز بدّه مراجعة، و{page.ServiceCount} طلب خدمة مكاتب مفتوح."),
            Cards = inventory.Cards, Actions = inventory.Actions,
            Suggestions = ar ? ["شو الحجوزات اللي بدها موافقتي؟", "كم شخص بتسع غرفة الاجتماع؟"] : ["Which reservations need review?", "How many people fit in a meeting room?"]
        };
    }

    internal static AssistantReply ReviewDraft(bool ar) => new()
    {
        Intent = "owner_guidance", Kind = "guidance",
        Title = ar ? "مسودة جاهزة للنسخ" : "Draft to copy",
        Message = ar
            ? "أهلًا! شكرًا إنك زرت مساحتنا. إذا عندك دقيقة، بنقدّر تترك تقييم عن تجربتك على NEXUS وتحكيلنا شو عجبك وشو ممكن نحسّن. رأيك بفرق معنا، وأهلًا وسهلًا فيك بأي وقت!"
            : "Hi! Thanks for visiting our workspace. If you have a minute, we'd love an honest review on NEXUS. Let us know what worked well and what we can improve. You're welcome back anytime!",
        Source = ar ? "مسودة فقط · ما انبعتت" : "Draft only · not sent",
        Actions = [new(ar ? "الرسائل" : "Messages", "/Owners/Messages")]
    };

    internal static AssistantReply ProjectGuide(string topic, bool ar)
    {
        string T(string en, string arabic) => ar ? arabic : en;
        switch(topic)
        {
            case "inventory":
                return Answer("My workspaces", "مساحاتي", "/Owners/Inventory",
                    "Open My spaces and choose Manage workspace. The listing, units, amenities and optional add-ons are configured there. Changes to the draft are not automatically published.",
                    "من «مساحاتي» افتح «Manage workspace». هناك بتعدّل بيانات المساحة والوحدات والمرافق والإضافات. حفظ المسودة لحاله ما بنشرها.");
            case "booking":
                return Answer("Bookings", "الحجوزات", "/Owners/Bookings",
                    "Open Bookings and select the reservation. If it still needs review, check its details before approving or declining. Approval alone does not mark it paid.",
                    "من «الحجوزات» افتح الحجز. إذا لسا بانتظار المراجعة، راجع التفاصيل قبل الموافقة أو الرفض. الموافقة لحالها ما بتسجّل الحجز مدفوع.");
            case "payments":
            case "payout":
                return Answer("Earnings & payouts", "الأرباح والسحب", "/Owners/Financials",
                    "In Earnings & payouts, check Available to request. Upcoming earnings are not available for withdrawal. If eligible, open Request payout, review the amount and method, and confirm it there. The demo does not transfer real money.",
                    "من «الأرباح والسحب» شوف المبلغ المتاح للطلب. أرباح الحجوزات القادمة لسا مش متاحة للسحب. إذا في مبلغ مؤهّل، افتح «Request payout» وراجع المبلغ والطريقة قبل التأكيد. الديمو ما بحوّل مصاري حقيقية.");
            case "approvals":
                return Answer("My workspaces", "مساحاتي", "/Owners/Inventory",
                    "Admin reviews a workspace after you submit it. Booking approvals are separate: those are handled in your Bookings page if the workspace uses manual approval.",
                    "الأدمن براجع المساحة بعد ما تبعثها للمراجعة. موافقة الحجز غير: بتعملها من صفحة الحجوزات إذا مساحتك مفعّلة المراجعة اليدوية.");
            case "cancellation":
                return Answer("Bookings", "الحجوزات", "/Owners/Bookings",
                    "Open the specific booking and check the available actions and review screen. Cancellation and refund consequences depend on that booking; chat does not cancel it.",
                    "افتح الحجز نفسه وراجع الإجراءات المتاحة وشاشة التأكيد. الإلغاء وأثره على الدفع بيعتمدوا على الحجز، والشات ما بيلغيه عنك.");
            case "contact" or "profile" or "notifications" or "security":
                return PlatformGuide.Answer(topic, "owner", ar);
            default: return Clarify(ar);
        }
        AssistantReply Answer(string link, string linkAr, string route, string message, string messageAr) => new()
        {
            Intent = "owner_guidance", Kind = "guidance",
            Source = T("NEXUS owner portal workflow", "خطوات مؤكّدة من بوابة صاحب المساحة"),
            Message = T(message, messageAr),
            Actions = [new(T(link, linkAr), route)]
        };
    }

    internal static AssistantReply UnitGuide(bool ar) => new()
    {
        Intent = "owner_guidance", Kind = "guidance", Source = ar ? "واجهة إدارة مساحات NEXUS" : "NEXUS workspace management",
        Message = ar
            ? "من مساحاتي افتح «Manage workspace» للمساحة المطلوبة. بقسم الوحدات، زِد العدد الكلي في «Meeting rooms» إذا بدك غرفة اجتماع، أو بالخانة المناسبة لنوع الوحدة. اضبط سعة الغرف الجديدة من «Capacities for new rooms»، وبعدها اضغط «Save unit counts». الوحدات الموجودة بتظل محفوظة."
            : "Open My Workspaces, then Manage workspace for the right space. In Units, increase the total under Meeting rooms or the appropriate unit type. Set the new room capacity under Capacities for new rooms, then choose Save unit counts. Existing units are kept.",
        Actions = [new(ar ? "مساحاتي" : "My workspaces", "/Owners/Inventory")]
    };
    internal static AssistantReply Clarify(bool ar) => new()
    {
        Intent = "help", Kind = "clarification", Source = "",
        Message = ar ? "ما عندي جواب مؤكّد لهالسؤال من بيانات NEXUS أو من طريقة شغله. إذا قصدك حجز معيّن، احكيلي رقمه؛ وإذا عن مساحة معيّنة، احكيلي اسمها."
            : "I don't have a verified answer from NEXUS data or project rules. If you mean a specific booking or workspace, include its reference or name.",
        Suggestions = ar ? ["كم حجز عندي هالأسبوع؟", "قديش متاح أسحب؟", "كم تقييم عندي؟"] :
            ["How many bookings this week?", "How much can I withdraw?", "How many reviews do I have?"]
    };
}

