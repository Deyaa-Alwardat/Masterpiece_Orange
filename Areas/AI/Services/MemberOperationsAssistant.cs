using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NEXUS_Masterpiece_Orange.Areas.AI.ViewModels;
using NEXUS_Masterpiece_Orange.Areas.Payments.Services;
using NEXUS_Masterpiece_Orange.Core.Entities.Users;
using NEXUS_Masterpiece_Orange.Infrastructure.Data;

namespace NEXUS_Masterpiece_Orange.Areas.AI.Services;

internal static class MemberOperationsAssistant
{
    internal static readonly string[] Topics = ["count","spend","payment","approval","fees"];
    internal static bool HasMemberContext(string role, string? intent) =>
        role=="user" && intent is ("member_count" or "member_payment" or "member_approval");

    internal static string? Match(string text)
    {
        var q=Clean(text);
        bool H(string p)=>Regex.IsMatch(q,p,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if (H(@"\b(?:b|bk|s|ex)\s*[-–#]\s*\d|(?:الغي|الغاء|ادفعلي|ادفع عني|احجزلي|cancel|refund|pay for me|book for me)"))
            return null;
        // Common personal payment questions should not depend on a model classification.
        if (H(@"\b(?:what|which)\s+payments?\s+(?:are|is)\s+due\b|\bwhat\s+(?:do\s+i\s+owe|is\s+due)\b|\bmy\s+(?:outstanding|due)\s+payments?\b|\bpayments?\s+(?:due|outstanding)\b|\u0627\u0644\u062f\u0641\u0639\u0627\u062a\s+\u0627\u0644\u0645\u0637\u0644\u0648\u0628[\u0629\u0647]\s+\u0645\u0646\u064a|\u0627\u0644\u062f\u0641\u0639\u0627\u062a\s+\u0627\u0644\u0644\u064a\s+\u0639\u0644\u064a|\u0643\u0645\s+\u0639\u0644\u064a\s+\u0627\u062f\u0641\u0639"))
            return "payment";
        bool bookings=H(@"حجز|حجوز|جلس|استشار|bookings?|reservations?|sessions?");
        if (H(@"(?:كم+|قديش|اديش|شو عدد|ايش عدد|احصي|how many|count(?: of)?|number of)") && bookings &&
            !H(@"كم\s+(?:بدي ادفع|دفعت|تكلفه|سعر)|هالحجز|this (?:booking|session)|room capacity|بانتظار|ناطر|موافق|await|pending|to pay")) return "count";
        if (H(@"بانتظار|ناطر|لسا|بعد|بدها|بده|بحاجه|شو ضل|ايش ضل|لازم|عالق|await|need|pending|stuck|still|which|what is left|anything") &&
            H(@"موافق|مراجع|القبول|قبول|ينقبل|قبل الدفع|confirmed by|approv|review")) return "approval";
        if (H(@"شو|ايش|كم|قديش|في اشي|اي حجز|لازم|لسا|ضلت|unpaid|which|do i have|what|need") &&
            H(@"ادفع|بانتظار الدفع|مش مدفوع|بدها دفع|بده دفع|علي دفع|دفعه علي|unpaid|to pay|awaiting payment|payment due"))
            return "payment";
        if (H(@"كم|قديش|ايش|شو|اجمالي|مجموع|how much|total|sum") &&
            H(@"دفعت|دافع|صرف|انخصم|spen[dt]|have i paid|already paid|paid bookings") &&
            !H(@"(?:على|له|لها|من)\s*(?:هالحجز|هالجلسه)|this (?:booking|session)|ولسا|ولا بعد|ولا لسا"))
            return "spend";
        return null;
    }

    private static string Clean(string text) => Regex.Replace(
        PlatformGuide.Clean(OllamaPlatformAssistant.NormalizeRepeatedArabic(text)).Replace('ة','ه').Replace('ى','ي'),
        @"[٠-٩۰-۹]", m => ((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(m.Value[0]))).ToString());

    private sealed record Range(DateOnly? From=null, DateOnly? Through=null, bool Invalid=false);
    private static Range ReadRange(string q, DateOnly today, bool spend)
    {
        var iso=Regex.Match(q,@"\b\d{4}-\d{2}-\d{2}\b");
        if(iso.Success) return DateOnly.TryParseExact(iso.Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)
            ? new(day,day) : new(Invalid:true);
        var slash=Regex.Match(q,@"(?<![\d/])(?<d>\d{1,2})/(?<m>\d{1,2})(?:/(?<y>\d{4}))?(?![\d/])");
        if(slash.Success)
        {
            var year=slash.Groups["y"].Success?int.Parse(slash.Groups["y"].Value):today.Year;
            var month=int.Parse(slash.Groups["m"].Value);var date=int.Parse(slash.Groups["d"].Value);
            return year>=1 && month is >=1 and <=12 && date>=1 && date<=DateTime.DaysInMonth(year,month)
                ? new(new DateOnly(year,month,date),new DateOnly(year,month,date)) : new(Invalid:true);
        }
        var dayInMonth=Regex.Match(q,@"(?:يوم|بتاريخ|تاريخ)\s*(?<d>\d{1,2})\b");
        if(dayInMonth.Success)
        {
            var date=int.Parse(dayInMonth.Groups["d"].Value);
            return date>=1 && date<=DateTime.DaysInMonth(today.Year,today.Month) ?
                new(new DateOnly(today.Year,today.Month,date),new DateOnly(today.Year,today.Month,date)) : new(Invalid:true);
        }
        if(Regex.IsMatch(q,@"بعد بكر[اه]|day after tomorrow"))return new(today.AddDays(2),today.AddDays(2));
        if(Regex.IsMatch(q,@"بكر[اه]|غدا|\btomorrow\b"))return new(today.AddDays(1),today.AddDays(1));
        if(Regex.IsMatch(q,@"مبارح|امبارح|امس|\byesterday\b"))return new(today.AddDays(-1),today.AddDays(-1));
        if(Regex.IsMatch(q,@"اليوم|لليوم|\btoday\b"))return new(today,today);
        var days=Regex.Match(q,@"(?:اخر|past|last)\s*(?<days>[0-9]{1,3})\s*(?:يوم|ايام|days?)");
        if(days.Success)
        {
            var n=int.Parse(days.Groups["days"].Value);
            return n is >=1 and <=365 ? new(today.AddDays(1-n),today) : new(Invalid:true);
        }
        if(Regex.IsMatch(q,@"الاسبوع|هالاسبوع|الشهر|هالشهر|last month|this month|this week|last week")){
            var period=AdminRevenueAssistant.Period(q,today.ToDateTime(TimeOnly.MinValue));
            return new(DateOnly.FromDateTime(period.From),DateOnly.FromDateTime(period.Through));
        }
        if(Regex.IsMatch(q,@"القادم|الجاي|upcoming|from now"))return new(today,null);
        if(Regex.IsMatch(q,@"من البدايه|من اول|كل الفتره|all time|ever"))return new();
        return spend?new(new DateOnly(today.Year,today.Month,1),today):new();
    }

    internal static async Task<AssistantReply> BuildAsync(NexusDbContext db, User account, AssistantRequest request, string topic, CancellationToken ct)
    {
        if(account.Role!="user"||account.Status!="active"||!Topics.Contains(topic)) throw new UnauthorizedAccessException();
        var ar=request.Language=="ar"; string T(string en,string le)=>ar?le:en;
        var reply=new AssistantReply {Intent="member_"+topic,Source=T("Your personal NEXUS booking records","سجلات حجوزاتك الشخصية في NEXUS")};
        var q=Clean(request.Prompt); var now=DateTime.UtcNow; var jordan=BookingTime.JordanNow;
        var range=ReadRange(q,DateOnly.FromDateTime(jordan),topic is ("spend" or "fees"));
        if(range.Invalid)
        {
            reply.Kind="clarification";reply.Message=T("That date or period isn't valid. Try a full date or a period of 1–365 days.","التاريخ أو الفترة مش واضحة. اكتبي تاريخ كامل أو فترة بين يوم و365 يوم.");
            return reply;
        }
        var sessionsOnly=Regex.IsMatch(q,@"جلس|استشار|expert sessions?|consultation");
        var spacesOnly=Regex.IsMatch(q,@"مساح|مكتب|غرف|workspace|meeting room|\bdesk")&&!sessionsOnly;
        var spaces=db.Bookings.AsNoTracking().Where(b=>b.UserId==account.Id&&b.Payer=="user"&&b.CompanyId==null);
        var sessions=db.Consultations.AsNoTracking().Where(c=>c.UserId==account.Id&&c.Payer=="user"&&c.CompanyId==null);
        if (sessionsOnly) spaces=spaces.Where(_=>false);
        if (spacesOnly) sessions=sessions.Where(_=>false);
        string Label(DateOnly? start,DateOnly? end)=>start==null?T("all dates","كل التواريخ"):
            end==null?T($"from {start:yyyy-MM-dd}",$"من {start:yyyy-MM-dd} وما بعده"):
            start==end?$"{start:yyyy-MM-dd}":$"{start:yyyy-MM-dd} – {end:yyyy-MM-dd}";
        var period=Label(range.From,range.Through);
        if(topic is ("spend" or "fees"))
        {
            DateTime Utc(DateOnly d)=>TimeZoneInfo.ConvertTimeToUtc(d.ToDateTime(TimeOnly.MinValue),BookingTime.Jordan);
            var lo=range.From is {} f?Utc(f):DateTime.MinValue;
            var hi=range.Through is {} t?Utc(t.AddDays(1)):DateTime.MaxValue;
            var paidSpaces=spaces.Where(b=>b.PaymentStatus=="paid"&&b.PaidAt>=lo&&b.PaidAt<hi&&b.Status!="cancelled");
            var paidSessions=sessions.Where(c=>c.PaymentStatus=="paid"&&c.PaidAt>=lo&&c.PaidAt<hi&&c.Status!="cancelled");
            var total=(await paidSpaces.SumAsync(b=>(decimal?)b.TotalFee,ct)??0m)+(await paidSessions.SumAsync(c=>(decimal?)c.TotalFee,ct)??0m);
            if(topic=="fees")
            {
                var workspaceFee=await paidSpaces.SumAsync(b=>(decimal?)b.ServiceFee,ct)??0m;
                var expertFee=await paidSessions.SumAsync(c=>(decimal?)c.ServiceFee,ct)??0m;
                string Amount(decimal value)=>value.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
                reply.Message=T(
                    $"Customer fees included in your personal booking payments: {Amount(workspaceFee+expertFee)} out of {Amount(total)} ({period}, by payment date). This is what was charged to you, not the commission deducted from providers.",
                    $"رسوم الخدمة اللي اندفعت منك ضمن حجوزاتك الشخصية: {Amount(workspaceFee+expertFee)} من إجمالي {Amount(total)} ({period}، حسب تاريخ الدفع). هاي رسومك إنتِ، مش عمولة مزوّد الخدمة.");
                reply.Cards.Add(new(T("Saved customer fees","الرسوم المسجّلة عليك"),
                    T("Amounts saved with the original payments.","المبالغ المسجّلة وقت الدفع، مش محسوبة بنسبة اليوم."),null,null)
                    { Facts=[new(T("Workspace booking fees","رسوم حجوزات المساحات"),Amount(workspaceFee)),new(T("Expert session fees","رسوم جلسات الخبراء"),Amount(expertFee))] });
                reply.Actions.Add(new(T("Personal reports","تقاريري"),"/Users/Reports"));
                return reply;
            }
            string Money(decimal amount)=>amount.ToString("0.00",CultureInfo.InvariantCulture)+" JOD";
            reply.Message=T($"Your personal booking payments: {Money(total)} ({period}, by payment date). Wallet top-ups, refunded records and company bookings are excluded.",
                $"دفعات حجوزاتك الشخصية: {Money(total)} ({period}، حسب تاريخ الدفع). ما حسبت شحن المحفظة أو المبالغ المسترجعة أو حجوزات الشركة.");
            reply.Actions.Add(new(T("Personal reports","تقاريري"),"/Users/Reports"));
            return reply;
        }
        if(range.From is {} from){spaces=spaces.Where(x=>x.BookingDate>=from);sessions=sessions.Where(x=>x.SessionDate>=from);}
        if(range.Through is {} through){spaces=spaces.Where(x=>x.BookingDate<=through);sessions=sessions.Where(x=>x.SessionDate<=through);}
        spaces=spaces.Where(b=>b.Status!="cancelled"&&b.Status!="expired"&&b.Status!="declined"&&b.PaymentStatus!="refunded"&&
            (b.Status!="approved"||b.PaymentStatus=="paid"||b.PayBy==null||b.PayBy>now));
        sessions=sessions.Where(c=>c.Status!="cancelled"&&c.Status!="expired"&&c.Status!="declined"&&c.PaymentStatus!="refunded"&&
            (c.Status!="approved"||c.PaymentStatus=="paid"||c.PayBy==null||c.PayBy>now));
        if(topic is "approval" or "payment")
        {
            var day=DateOnly.FromDateTime(jordan);var time=TimeOnly.FromDateTime(jordan);
            spaces=spaces.Where(b=>b.BookingDate>day || b.BookingDate==day&&(b.StartTime==null||b.StartTime>=time));
            sessions=sessions.Where(c=>c.SessionDate>day || c.SessionDate==day&&c.SessionTime>=time);
            if(topic=="approval")
            {
                spaces=spaces.Where(b=>b.Status=="pending"&&b.PaymentStatus!="paid"&&(b.ReviewBy==null||b.ReviewBy>now));
                sessions=sessions.Where(c=>c.Status=="requested"&&c.PaymentStatus!="paid");
            }
            else
            {
                spaces=spaces.Where(b=>b.Status=="approved"&&(b.PaymentStatus=="unpaid"||b.PaymentStatus=="invoiced"));
                sessions=sessions.Where(c=>c.Status=="approved"&&(c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced"));
            }
        }
        if(topic=="count"&&Regex.IsMatch(q,@"مدفوع|\bpaid\b")&&!Regex.IsMatch(q,@"مش مدفوع|غير مدفوع|unpaid|not paid"))
        {
            spaces=spaces.Where(b=>b.PaymentStatus=="paid");sessions=sessions.Where(c=>c.PaymentStatus=="paid");
        }
        else if(topic=="count"&&Regex.IsMatch(q,@"مش مدفوع|غير مدفوع|unpaid|not paid"))
        {
            spaces=spaces.Where(b=>b.PaymentStatus=="unpaid"||b.PaymentStatus=="invoiced");sessions=sessions.Where(c=>c.PaymentStatus=="unpaid"||c.PaymentStatus=="invoiced");
        }
        var nSpace=await spaces.CountAsync(ct);var nSession=await sessions.CountAsync(ct);var totalCount=nSpace+nSession;
        var due=topic=="payment" && totalCount>0
            ? (await spaces.SumAsync(b=>(decimal?)b.TotalFee,ct)??0m)+(await sessions.SumAsync(c=>(decimal?)c.TotalFee,ct)??0m) : 0m;
        var list=spaces.Select(b=>new AssistantBookingCounts.Item {Id=b.Id,Session=false,Date=b.BookingDate,Time=b.StartTime,Status=b.Status,Payment=b.PaymentStatus});
        var meetings=sessions.Select(c=>new AssistantBookingCounts.Item {Id=c.Id,Session=true,Date=c.SessionDate,Time=c.SessionTime,Status=c.Status,Payment=c.PaymentStatus});
        reply.Actions.Add(new(T("My bookings","حجوزاتي"),"/Users/Bookings"));
        if(request.CountDates||topic is "approval" or "payment")
            await AssistantBookingCounts.AddDatesAsync(reply,list,"user",ar,ct,meetings);
        if(!request.CountDates)
        {
            var dateText=range.From.HasValue||range.Through.HasValue?" ("+period+")":"";
            reply.Message=topic switch {
                "approval"=>T($"{totalCount} personal requests still need approval{dateText}. Approval comes before payment.", $"في {totalCount} طلب شخصي لسا بانتظار الموافقة{dateText}. الدفع بيجي بعد الموافقة."),
                "payment" when totalCount>0=>T($"You have {totalCount} approved personal bookings awaiting payment, totalling {due:0.00} JOD{dateText}. Nothing was charged from chat.", $"عندك {totalCount} حجز شخصي موافَق عليه بانتظار الدفع{dateText}، بإجمالي {due:0.00} JOD. الشات ما نفّذ أي دفع."),
                "payment"=>T("You have nothing due on approved personal bookings. If you mean a new booking, tell me the space, desk or room, and duration.", "حاليًا ما عليك مبلغ مستحق على حجوزاتك الشخصية الموافَق عليها. إذا قصدك حجز جديد، احكيلي بأي مساحة: مكتب ولا غرفة، وكم ساعة؟"),
                _=>T($"I found {totalCount} personal bookings{dateText}: {nSpace} workspace reservations and {nSession} expert sessions.", $"طلع عندك {totalCount} حجز شخصي{dateText}: {nSpace} للمساحات و{nSession} لجلسات الخبراء.")
            };
        }
        return reply;
    }
}

