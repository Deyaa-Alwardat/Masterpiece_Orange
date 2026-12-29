using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

// Only links emitted by the server on the previous turn can establish a record focus.
internal static class AssistantRecordFollowup
{
    private static readonly Regex RecordLink = new(@"^/(?:(?<owner>Owners/Bookings)/Details/(?<id>[1-9][0-9]*)|(?<expert>Experts/Meetings)/Details/(?<id>[1-9][0-9]*)|(?<admin>Admin/Management)/Details/(?<id>[1-9][0-9]*)\?kind=(?<kind>bookings|sessions)|(?:(?<user>Users/Bookings)|(?<company>Companies/Bookings))/Details/(?<id>[1-9][0-9]*)\?kind=(?<kind>spaces|sessions))$", RegexOptions.CultureInvariant);
    internal static string[] References(string role, AssistantReply reply) => reply.Cards
        .Select(c => c.Action?.Url).Where(url => Parse(role, url) is not null)
        .Distinct(StringComparer.Ordinal).Take(8).Select(url => url!).ToArray();

    internal static (int Id, bool Session)? Parse(string role, string? url)
    {
        if (role is not ("admin" or "owner" or "expert" or "user" or "company") || url is null) return null;
        var m = RecordLink.Match(url);
        return m.Success && m.Groups[role].Success && int.TryParse(m.Groups["id"].Value, out var id)
            ? (id, role == "expert" || m.Groups["kind"].Value == "sessions") : null;
    }

    internal static bool MentionsPercentage(string q) => Regex.IsMatch(PlatformGuide.Clean(q), @"نسب[هة]|نسبتي|بالم(?:ي[هة]|ئ[هة])|بالمئه|%|percent", RegexOptions.IgnoreCase);
    internal static bool IsSharePercentage(string q) => MentionsPercentage(q) && Regex.IsMatch(PlatformGuide.Clean(q),
        @"(?:بص+ف+ي?لي|بص+ف+ي?ل?ي?|بيصف[ىي]|بضللي|بيضللي|بضل الي|بروحلي|بتوصلني|باخذ|باخد|بتنخصم|اقتطاع|نسبتي|ح[صس](?:تي|ه الخبير)|نصيبي|من العموله|commission|my share|i keep|net share)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static string? Field(string prompt)
    {
        if (IsSharePercentage(prompt) && !Regex.IsMatch(prompt, @"\p{Nd}")) return "share";
        var q = PlatformGuide.Clean(prompt).Replace('ة','ه').Replace('ى','ي').Trim(' ', '.', '!', '?', '؟', '،');
        q = Regex.Replace(q.Replace("ـ", ""), @"\s+", " ");
        q = Regex.Replace(q, @"^(?:(?:طيب+|تمام+|ok(?:ay)?|and|so)\s*[,،:]?\s*)+", "", RegexOptions.IgnoreCase);
        if (q.Length is 0 or > 105) return null;
        bool H(string pattern) => Regex.IsMatch(q, "^(?:و\\s*|and\\s+)?(?:" + pattern + ")$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (H(@"(?:قديش|كم|شو)?\s*(?:مجموعهم|اجماليهم|مجموع الحجوزات|اجمالي الحجوزات|المجموع الكلي|total of them|their total|how much altogether|total combined)")) return "group_total";
        const string record = @"(?:ه(?:اد|اي|ذا|ذه)(?:\s+(?:الحجز|الجلسه|الموعد))?|(?:نفس\s+)?(?:الحجز|الجلسه|الموعد)(?:\s+(?:هاد|هاي|هذا))?|(?:this|that|the|same)\s+(?:booking|session|reservation)|it)";
        if (H(@"(?:امتي|امتا|متي|لايمتي|لاي وقت|امتى).{0,22}(?:ادفع|اسدد)(?:ه|ها)?|(?:شو|متي) (?:مهله|اخر موعد) الدفع|payment deadline|when (?:do i|must i) pay|pay by when")) return "deadline";
        const string suffix = @"(?:\s+(?:بالزبط|بالضبط|هل[اأ]|هسا|الان|again|exactly|now))?";
        if (H(@"(?:متي|امتي|امتا|ايمتا|متي موعده|متي موعدها|(?:ب\s*)?اي ساعه|(?:ب\s*)?اي تاريخ|شو التاريخ|شو تاريخه|شو تاريخها|شو مواعيدهم|متي مواعيدهم|شو تواريخهم|اي تواريخ|تواريخهم|ورجيني مواعيدهم|اعطيني تواريخهم|الساعه كم|what date|which date|what dates|when are they|show me their dates|كم الساعه|اي يوم|عالكم(?: بتبلش| ببلش)?(?: الزياره| الجلسه| الحجز)?|شو موعده|شو موعدها|متي ببلش|متي بتبلش|متي بخلص|متي بتخلص|متي [اأ]بلش|وقته|وقتها|when(?: is it| does it (?:start|end))?|what (?:day|time)(?: is it)?)" + suffix) ||
            H(@"(?:متي|امتي|امتا|اي ساعه|اي يوم|شو موعد)\s+" + record + suffix)) return "time";
        if (H(@"(?:مع مين|مع من|مين معه|مين الحاضر|مين صاحب الحجز|مين الزبون|مين العميل|مين حاجز|مين حجزه|مين حجزها|حجز مين|اسم العميل|لمين|لمَن|مع مين الجلسه|who(?: booked it| is it with| is the (?:customer|client))?|with whom|who with)" + suffix)) return "person";
        if (H(@"(?:وين|وينها|وينه|اين|وين مكانه|وين مكانها|شو المكان|وين المكان|شو العنوان|شو عنوانه|شو عنوانها|عنوانه|عنوانها|وين بتنعمل|اونلاين|اون لاين|حضوري|وجاهي|اونلاين ولا حضوري|حضوري ولا اونلاين|هل (?:هي |هو )?(?:اونلاين|اون لاين|حضوري|وجاهي)|is (?:it|this session|the session) (?:online|in person)|وين (?:الحجز|الجلسه)|كيف (?:بدي |بقدر )?(?:اصل|اوصل|تصل|توصلي)(?:له|لها| اليه| اليها)?|وين (?:اللنك|الرابط)|شو رابطها|شو رابطه|(?:رابط|لينك|لنك) (?:الجلسه|الاجتماع)|(?:كيف|وين|من وين) (?:ادخل|انضم|افوت)(?: عليها| عليه| للجلسه| لهاي الجلسه)?|where(?: is it)?|how (?:do i |to )?join(?: it| the session)?|(?:is it )?online or in person|(?:join|meeting) link)" + suffix)) return "place";
        if (H(@"(?:(?:هل\s+)?(?:اندفع|اندفعت|دفع|دفعوا|مدفوع|مدفوعه|تم الدفع|دافع|دافعه)(?:\s+(?:العميل|الزبون|المبلغ|" + record + @"))?|شو حاله الدفع|شو وضع الدفع|(?:is|was) (?:it|" + record + @") paid|payment status|did (?:they|the client|the customer) pay)" + suffix)) return "payment";
        if (H(@"(?:(?:قديش|اديش|كم)(?:\s+(?:دفع|دفعوا|المبلغ|السعر|التكلفه|كلف|كلفت|سعره|سعرها|تكلفته|تكلفتها|قيمته|قيمتها|دفع العميل|دفع الزبون|طلع عليه|طلعت عليه))?|تفصيل (?:السعر|المبلغ)|how much(?: (?:was it|did (?:they|the customer|the client) pay|does it cost))?|price breakdown)" + suffix) ||
            H(@"(?:كم|قديش|اديش)\s+(?:سعر|تكلفه|مبلغ)\s+" + record + suffix)) return "price";
        if (H(@"(?:(?:كم|قديش|اديش) (?:حصتي|ربحي|صافي ربحي|بطلعلي|اخذت منه|اخدت منه|باخد منه|باخذ منه|باخد منها|باخذ منها|العموله|عموله المنصه)|حصتي منه|حصتي منها|نصيبي منه|نصيبي منها|what is my share|my share|how much (?:do i earn|is my share)|platform commission)" + suffix)) return "share";
        if (H(@"(?:(?:شو|ايش|ما) (?:حالته|حالتها|وضعه|وضعها|صار عليه|صار عليها)|شو (?:حاله|وضع)\s+" + record + @"|شو ضل|شو بعدين|شو الخطوه الجايه|هل (?:هو |هي )?(?:مؤكد|مؤكده|مقبول|مقبوله)|ليش(?: هيك)?|why(?: is it (?:like that|pending))?|what(?:'s| is) (?:its status|next)|is it (?:confirmed|approved))" + suffix)) return "status";
        if (H(@"(?:عن شو|موضوعها شو|موضوعه شو|شو موضوعها|شو موضوعه|شو عنوانها|شو عنوانه|عن شو الجلسه|what is it about|what is the topic)" + suffix)) return "subject";
        if (H(@"(?:وضح(?:لي| لي|ها|ه)?|اشرح(?:لي| لي|ها|ه)?|يعني شو|شو يعني|تفاصيل(?:ه|ها)?|احكيلي (?:عنه|عنها|اكثر|اكتر)|اعطيني تفاصيل(?:ه|ها)?|(?:شو|اعطيني|ورجيني) تفاصيل\s+" + record + @"|explain(?: it| that)?|(?:more|show me the) details)" + suffix)) return "details";
        return null;
    }

    internal static bool IsOrdinal(string prompt)
    {
        var q = PlatformGuide.Clean(prompt).Replace('ة','ه').Replace('ى','ي').Trim(' ', '.', '!', '?', '؟', '،');
        return Regex.IsMatch(q, @"^(?:قصدي\s+)?(?:الاول|الاولي|اول واحد|اول وحده|الثاني|الثانيه|تاني واحد|تاني وحده|الثالث|الثالثه|first|second|third|the (?:first|second|third) one)$");
    }

    internal static string? SelectReference(string role, string prompt, string[] choices)
    {
        var q = PlatformGuide.Clean(prompt).Replace('ة','ه').Replace('ى','ي').Trim(' ', '.', '!', '?', '؟', '،');
        var m = Regex.Match(q, @"^(?:(?:قصدي|رقم|الحجز|الجلسه|i meant|number)\s+)?(?<type>b|bk|s|ex)?\s*[-–—#]?\s*(?<id>[0-9٠-٩۰-۹]{1,10})$", RegexOptions.IgnoreCase);
        if (!m.Success)
        {
            var ordinal = (q.StartsWith("قصدي ", StringComparison.Ordinal) ? q[5..].TrimStart() : q) switch {
                "الاول" or "الاولي" or "اول واحد" or "اول وحده" or "first" or "the first one" => 0,
                "الثاني" or "الثانيه" or "تاني واحد" or "تاني وحده" or "second" or "the second one" => 1,
                "الثالث" or "الثالثه" or "third" or "the third one" => 2,
                _ => -1
            };
            return ordinal >= 0 && ordinal < choices.Length ? choices[ordinal] : null;
        }
        var digits = string.Concat(m.Groups["id"].Value.Select(c => (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))));
        if (!int.TryParse(digits, out var id)) return null;
        var prefix = m.Groups["type"].Value;
        var matches = choices.Where(url => Parse(role, url) is { } item && item.Id == id &&
            (prefix.Length == 0 || item.Session == (prefix is "s" or "ex"))).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    internal static string? BuyerReference(string role, string prompt)
    {
        if (role is not ("user" or "company")) return null;
        var m = Regex.Match(PlatformGuide.Clean(prompt), @"(?<![\p{L}\p{Nd}-])(?<type>b|bk|s|ex)\s*[-–—#]\s*(?<id>[0-9٠-٩۰-۹]{1,9})(?![\p{L}\p{Nd}-])");
        if (!m.Success) return null;
        var digits = string.Concat(m.Groups["id"].Value.Select(c => (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))));
        if (!int.TryParse(digits, out var id) || id <= 0) return null;
        return (role == "user" ? "/Users/Bookings/Details/" : "/Companies/Bookings/Details/") + id +
            (m.Groups["type"].Value is "s" or "ex" ? "?kind=sessions" : "?kind=spaces");
    }

    private sealed record Record(string Label, string? Customer, string? Location, DateOnly Date, TimeOnly? Start,
        TimeOnly? End, string Mode, string Status, string Payment, decimal Total, decimal Base, decimal Extras, decimal Fee,
        decimal Discount, decimal Commission, DateTime? PayBy);

    internal static async Task<AssistantReply> AnswerAsync(NexusDbContext db, PayoutService payouts, User account,
        AssistantRequest request, string field, string[] references, CancellationToken ct)
    {
        var ar = request.Language == "ar";
        string T(string en, string arabic) => ar ? arabic : en;
        var reply = new AssistantReply { Intent = "record_followup", Source = T("Verified NEXUS booking records", "سجل الحجز الفعلي في NEXUS") };
        string Reference(string url)
        {
            var item = Parse(account.Role, url)!.Value;
            return (item.Session ? "S-" : "B-") + item.Id;
        }
        if(field=="group_total" && account.Role is ("user" or "company"))
        {
            var keys=references.Select(url=>Parse(account.Role,url)).Where(k=>k.HasValue).Select(k=>k!.Value).Distinct().Take(12).ToArray();
            if(keys.Length==0){reply.Kind="clarification";reply.Message=T("Which bookings do you want to add together?","أي حجوزات بدك أجمعهم؟");return reply;}
            var values=new List<decimal>();
            foreach(var groupKey in keys)
            {
                decimal? total=groupKey.Session
                    ? await db.Consultations.AsNoTracking().Where(c=>c.Id==groupKey.Id&&(account.Role=="user"&&c.UserId==account.Id&&c.Payer=="user"&&c.CompanyId==null||account.Role=="company"&&account.CompanyId.HasValue&&c.Payer=="company"&&c.CompanyId==account.CompanyId)).Select(c=>(decimal?)c.TotalFee).SingleOrDefaultAsync(ct)
                    : await db.Bookings.AsNoTracking().Where(b=>b.Id==groupKey.Id&&(account.Role=="user"&&b.UserId==account.Id&&b.Payer=="user"&&b.CompanyId==null||account.Role=="company"&&account.CompanyId.HasValue&&b.Payer=="company"&&b.CompanyId==account.CompanyId)).Select(b=>(decimal?)b.TotalFee).SingleOrDefaultAsync(ct);
                if(total is null){reply.Kind="clarification";reply.Message=T("I couldn't verify all of those records in your account, so I won't guess a total.","ما قدرت أتأكد من كل السجلات بحسابك، فما رح أخمّن المجموع.");return reply;}
                values.Add(total.Value);
            }
            reply.Kind="account";reply.RecordReferences=references;reply.Message=T($"The saved total of the {values.Count} referenced bookings and sessions is {values.Sum():0.00} JOD. This adds those specific records, not a new payment.",$"مجموع المبالغ المسجلة للـ{values.Count} حجوزات وجلسات اللي حكينا عنهم هو {values.Sum():0.00} JOD. جمعت السجلات المذكورة فقط، وما بدأت أي دفعة.");
            return reply;
        }
        if (references.Length != 1)
        {
            reply.Kind = "clarification";
            reply.Message = T("Which record do you mean? Tell me the reference: ", "أي حجز قصدك؟ احكيلي رقمه: ") +
                string.Join(ar ? "، " : ", ", references.Select(Reference)) + ".";
            reply.RecordReferences = references;
            reply.PendingRecordField = field;
            return reply;
        }
        var url = references[0]; var key = Parse(account.Role, url);
        if (key is null) throw new InvalidOperationException("Invalid assistant record reference.");
        var (id, session) = key.Value;
        var reference = Reference(url);
        Record? row;
        if (session)
            row = await db.Consultations.AsNoTracking().Where(c => c.Id == id &&
                (account.Role == "admin" ||
                    account.Role == "user" && c.UserId == account.Id && c.Payer == "user" && c.CompanyId == null ||
                    account.Role == "company" && account.CompanyId.HasValue && c.Payer == "company" && c.CompanyId == account.CompanyId ||
                    account.Role == "expert" &&
                    db.Experts.Any(e => e.Id == c.ExpertId && e.UserId == account.Id && e.Status == "approved")))
                .Select(c => new Record(c.Topic, account.Role == "user" || account.Role == "company" ?
                    (from e in db.Experts join u in db.Users on e.UserId equals u.Id where e.Id == c.ExpertId select u.Name).FirstOrDefault() :
                    db.Users.Where(u => u.Id == c.UserId).Select(u => u.Name).FirstOrDefault(),
                    db.Spaces.Where(s => s.Id == c.SpaceId).Select(s => s.Name + " - " + s.City + (s.Address == null || s.Address == s.City ? "" : " - " + s.Address)).FirstOrDefault(),
                    c.SessionDate, c.SessionTime, null, c.Mode, c.Status, c.PaymentStatus,
                    c.TotalFee, c.BaseFee, 0m, c.ServiceFee, c.DiscountAmount, c.ExpertCommission, c.PayBy)).SingleOrDefaultAsync(ct);
        else
            row = await (from b in db.Bookings.AsNoTracking() join s in db.Spaces.AsNoTracking() on b.SpaceId equals s.Id
                         where b.Id == id && (account.Role == "admin" || account.Role == "owner" && s.OwnerId == account.Id ||
                             account.Role == "user" && b.UserId == account.Id && b.Payer == "user" && b.CompanyId == null ||
                             account.Role == "company" && account.CompanyId.HasValue && b.Payer == "company" && b.CompanyId == account.CompanyId)
                         select new Record(s.Name, b.Payer == "company" ?
                             db.Companies.Where(c => c.Id == b.CompanyId).Select(c => c.Name).FirstOrDefault() :
                             db.Users.Where(u => u.Id == b.UserId).Select(u => u.Name).FirstOrDefault(),
                             s.Name + " - " + s.City + (s.Address == null || s.Address == s.City ? "" : " - " + s.Address),
                             b.BookingDate, b.StartTime, b.EndTime, "space", b.Status, b.PaymentStatus,
                             b.TotalFee, b.BaseFee, b.AddonsFee, b.ServiceFee, b.DiscountAmount, b.OwnerCommission, b.PayBy)).SingleOrDefaultAsync(ct);
        if (row is null)
        {
            reply.Message = T("I couldn't verify that record in your account.", "ما قدرت أتأكد من هالسجل ضمن صلاحيات حسابك.");
            return reply;
        }
        reply.RecordReferences = references;
        var now = DateTime.UtcNow;
        var payment = row.Payment switch {
            "paid" => T("Paid", "مدفوع"), "unpaid" => T("Not paid", "مش مدفوع"), "invoiced" => T("Invoice issued; payment not confirmed", "صدرت فاتورة ولسا الدفع مش مؤكّد"),
            "refunded" => T("Refunded", "انردّ المبلغ"), _ => T("Payment not verified", "الدفع مش مؤكّد")
        };
        var status = row.Status switch {
            "confirmed" => T("Confirmed", "مؤكّد"), "completed" => T("Completed", "مكتمل"),
            "pending" or "requested" => T("Awaiting review", "بانتظار المراجعة"),
            "approved" when row.Payment != "paid" && row.PayBy <= now => T("Payment deadline passed", "انتهت مهلة الدفع"),
            "approved" when row.Payment != "paid" => T("Approved; awaiting payment", "مقبول ولسا بانتظار الدفع"),
            "approved" => T("Approved", "مقبول"), "expired" => T("Expired", "منتهي"),
            "cancelled" => T("Cancelled", "ملغى"), "declined" => T("Declined", "مرفوض"), _ => T("Status not verified", "الحالة مش مؤكدة")
        };
        var time = row.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
            (row.Start is { } start ? $" · {start:HH:mm}" + (row.End is { } end ? $"–{end:HH:mm}" : "") : T(" · full day", " · يوم كامل")) + T(" (Amman time)", " (بتوقيت عمّان)");
        string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture) + " JOD";
        reply.Message = field switch {
            "time" => time,
            "subject" => row.Label,
            "person" when session && account.Role is ("user" or "company") => row.Customer is { Length: > 0 } provider
                ? T("Your expert: ", "الخبير: ") + provider : T("No expert name is recorded.", "ما في اسم خبير مسجّل."),
            "person" => row.Customer is { Length: > 0 } customer ? T("Booked by: ", "الحجز باسم: ") + customer : T("No customer name is recorded.", "ما في اسم عميل محفوظ لهالحجز."),
            "payment" => payment + (row.Payment == "paid" ? " · " + Money(row.Total) : "") + ".",
            "price" => T("Saved booking total: ", "إجمالي الحجز المسجّل: ") + Money(row.Total) +
                (row.Payment == "paid" ? "." : T(" (not a confirmed payment).", "، وهذا مش تأكيد إنّه اندفع.")),
            "place" when row.Mode == "online" && account.Role == "admin" => T("This is an online session. Only its authorized participants can join from their session details.", "هاي جلسة أونلاين. بس أطراف الجلسة بقدروا ينضمّوا من صفحة تفاصيلها."),
            "place" when row.Mode == "online" && row is { Status: "confirmed", Payment: "paid" } =>
                T("This session is online. Open its details and use Join when available. The join window starts 15 minutes before the scheduled start.", "هاي الجلسة أونلاين. من تفاصيل الجلسة اضغطي Join لما يظهر؛ فترة الانضمام بتبلّش قبل الموعد بـ15 دقيقة."),
            "place" when row.Mode == "online" => T("This session is online. A join option requires a confirmed, paid session.", "هاي الجلسة أونلاين. خيار الانضمام بده جلسة مؤكّدة ومدفوعة."),
            "place" => row.Location is { Length: > 0 } place ? T("Saved location: ", "المكان المسجّل: ") + place : T("No location is recorded.", "ما في موقع مسجّل لهالجلسة."),
            "deadline" when row.Payment=="paid" => T("Already paid. Nothing else is due for this record.", "هالحجز مدفوع، ما عليك دفعة ثانية إله."),
            "deadline" when row.Status is ("pending" or "requested") => T("It still needs approval. The booking is not ready for payment.", "لسا بانتظار الموافقة، فما صار وقت الدفع."),
            "deadline" when row.Status=="approved" && row.PayBy is {} deadline => (deadline<=now ? T("The payment window ended at ", "انتهت مهلة الدفع بتاريخ ") :
                T("The recorded payment deadline is ", "آخر موعد مسجّل للدفع هو ")) +
                TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(deadline,DateTimeKind.Utc),BookingTime.Jordan).ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture) +
                T(" (Amman time)."," بتوقيت عمّان."),
            "deadline" => T("No current payment deadline is recorded for this status.","ما في مهلة دفع حالية مسجّلة لهالحالة."),
            "status" => status + " · " + payment + ".",
            "fee" or "share" when account.Role is ("user" or "company") =>
                T("The recorded service fee charged to you was ", "رسوم الخدمة المسجّلة عليك كانت ") + Money(row.Fee) + ".",
            "share" => T("Platform commission deducted from the provider: ", "عمولة المنصة المخصومة من مقدّم الخدمة: ") + Money(row.Commission) + ".",
            _ => row.Label + " · " + time + " · " + status + " · " + payment + "."
        };
        reply.Message = reference + ": " + reply.Message;
        if (field == "share" && account.Role == "expert" && session)
        {
            var earning = (await payouts.ReadExpertReportEarningsAsync(account.Id, [id], now, ct)).SingleOrDefault();
            reply.Message += earning is null ? T(" No verified payout share for this session.", " ما في حصة أرباح مؤكّدة لهالجلسة.") :
                T(" Your recorded share: ", " حصتك المسجّلة: ") + Money(earning.Net) + ".";
            if (earning is not null && row.Base > 0 && MentionsPercentage(request.Prompt))
            {
                var percent = (earning.Net * 100m / row.Base).ToString("0.##", CultureInfo.InvariantCulture) + "%";
                reply.Message += T($" That's {percent} of this session's recorded base price.", $" هاي {percent} من السعر الأساسي المسجّل لهالجلسة.");
            }
        }
        if (field == "share" && account.Role == "owner" && !session)
        {
            var earning = (await payouts.ReadOwnerReportEarningsAsync(account.Id, [id], now, ct)).SingleOrDefault();
            reply.Message += earning is null ? T(" No verified payout share for this booking.", " ما في حصة أرباح مؤكّدة لهالحجز.") :
                T(" Your recorded share: ", " حصتك المسجّلة: ") + Money(earning.Net) + ".";
        }
        if (field == "price")
        {
            List<AssistantFact> facts = [new(T("Base price", "السعر الأساسي"), Money(row.Base))];
            if (row.Extras != 0) facts.Add(new(T("Add-ons", "الإضافات"), Money(row.Extras)));
            if (row.Fee != 0) facts.Add(new(T("Customer fee", "رسوم العميل"), Money(row.Fee)));
            if (row.Discount != 0) facts.Add(new(T("Discount", "الخصم"), Money(-row.Discount)));
            var adjustment = row.Total - (row.Base + row.Extras + row.Fee - row.Discount);
            if (adjustment != 0) facts.Add(new(T("Recorded adjustment", "فرق مسجّل"), Money(adjustment)));
            reply.Cards.Add(new(reference, row.Label, Money(row.Total), null) { Facts = facts });
        }
        reply.Actions.Add(new(T("Open details", "فتح التفاصيل"), url));
        return reply;
    }
}

